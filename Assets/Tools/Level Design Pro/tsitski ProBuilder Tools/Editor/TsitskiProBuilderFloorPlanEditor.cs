using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEngine;
using UnityEngine.ProBuilder;
using Tsitski.Core;

namespace Tsitski.ProBuilderTools {
    [CustomEditor(typeof(TsitskiProBuilderFloorPlan))]
    [CanEditMultipleObjects]
    [InitializeOnLoad]
    public class TsitskiProBuilderFloorPlanEditor : UnityEditor.Editor, ITsitskiPathSplitter {
        private static readonly int RectSelectHash = "ProBuilderFloorPlanRectSelect".GetHashCode();

        static TsitskiProBuilderFloorPlanEditor() => EditorApplication.hierarchyChanged += TrackRemovedParts;

        private static void TrackRemovedParts() {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            foreach (TsitskiProBuilderFloorPlan plan in TsitskiProBuilderFloorPlan.All) {
                if (!plan)
                    continue;

                Undo.RecordObject(plan, "Remove Floor Plan Layer");
                if (plan.CollectRemoved())
                    UnityEditor.EditorUtility.SetDirty(plan);
            }
        }

        private Vector2 _rectStart;
        private Vector2 _rectEnd;
        private PathPointHandles _path;
        private readonly List<PathPointHandles> _walls = new();

        private IEnumerable<PathPointHandles> allHandles => _walls.Prepend(_path);
        private bool anySelected => allHandles.Any(h => h.selected.Count > 0);

        private void OnEnable() {
            _path = new PathPointHandles(Repaint);
            _path.Selected += () => ClearOthers(_path);
        }

        private void ClearOthers(PathPointHandles keep) {
            foreach (PathPointHandles other in allHandles)
                if (other != keep)
                    other.selected.Clear();
        }

        private PathPointHandles WallHandles(int index) {
            while (_walls.Count <= index) {
                PathPointHandles handles = new(Repaint) { pathColor = HandleTheme.Secondary, deletesPath = true, openMinimum = 2 };
                handles.Selected += () => ClearOthers(handles);
                _walls.Add(handles);
            }
            return _walls[index];
        }

        private static bool Closed(TsitskiProBuilderFloorPlan plan) => plan.closed && plan.path.Count >= 3;

        bool ITsitskiPathSplitter.CanSplitPath() =>
            _path != null && target is TsitskiProBuilderFloorPlan plan && !plan.floor && plan.path != null &&
            TsitskiPathSplit.CanSplitPieces(plan.path.Count, Closed(plan), _path.selected, 1, 2);

        void ITsitskiPathSplitter.SplitPath() {
            TsitskiProBuilderFloorPlan plan = (TsitskiProBuilderFloorPlan)target;
            List<Vector3> points = new(plan.path);
            List<float> radii = PointRounding.Synced(plan.pathRadii, points.Count);
            void Assign(TsitskiProBuilderFloorPlan owner, List<int> indices) {
                owner.path = TsitskiPathSplit.Pick(points, indices);
                owner.pathRadii = TsitskiPathSplit.PieceRadii(indices, radii);
                owner.closed = false;
                owner.Rebuild();
            }

            TsitskiPathSplit.SplitPieces(plan, points.Count, Closed(plan), _path.selected.ToList(), 1, 2, TsitskiPathSplit.Duplicate, Assign, Assign, _ => { });
            _path.selected.Clear();
        }

        private void OnDisable() {
            UnityEditor.Tools.hidden = false;
            SetSuspended(target as TsitskiProBuilderFloorPlan, false);
        }

        private static void SetSuspended(TsitskiProBuilderFloorPlan plan, bool suspended) {
            if (plan && plan.TryGetComponent(out ProBuilderMesh mesh))
                ProBuilderCutSystem.SetSuspended(mesh, suspended);
        }

        public override void OnInspectorGUI() {
            serializedObject.Update();
            SerializedProperty statsProperty = serializedObject.FindProperty(nameof(TsitskiProBuilderFloorPlan.stats));
            bool usesStats = !statsProperty.hasMultipleDifferentValues && statsProperty.objectReferenceValue;
            SerializedProperty floorProperty = serializedObject.FindProperty(nameof(TsitskiProBuilderFloorPlan.floor));
            bool usesFloor = floorProperty.hasMultipleDifferentValues || floorProperty.objectReferenceValue;

            TsitskiInspector.Headers headers = new();
            SerializedProperty property = serializedObject.GetIterator();
            for (bool enter = true; property.NextVisible(enter); enter = false) {
                headers.Next(property);
                if (property.name == "m_Script") {
                    using (new EditorGUI.DisabledScope(true))
                        EditorGUILayout.PropertyField(property);
                    continue;
                }

                TsitskiProBuilderFloorPlan shown = (TsitskiProBuilderFloorPlan)target;
                if (property.name is nameof(TsitskiProBuilderFloorPlan.height) or nameof(TsitskiProBuilderFloorPlan.storeHeight) && usesStats && shown.heightInStats ||
                    property.name == nameof(TsitskiProBuilderFloorPlan.thickness) && usesStats && shown.thicknessInStats)
                    continue;
                if (property.name is nameof(TsitskiProBuilderFloorPlan.alignment) or nameof(TsitskiProBuilderFloorPlan.wallsAroundHoles)
                        or nameof(TsitskiProBuilderFloorPlan.squareCorners) or nameof(TsitskiProBuilderFloorPlan.loopCutStep)
                        or nameof(TsitskiProBuilderFloorPlan.verticalLoopCutStep) or nameof(TsitskiProBuilderFloorPlan.applyCutsToProBuilderMesh)
                        or nameof(TsitskiProBuilderFloorPlan.bevelCuts) or nameof(TsitskiProBuilderFloorPlan.roofStats)
                        or nameof(TsitskiProBuilderFloorPlan.polygonRoofStats)
                        or nameof(TsitskiProBuilderFloorPlan.layers) or nameof(TsitskiProBuilderFloorPlan.insideMaterial) or nameof(TsitskiProBuilderFloorPlan.outsideMaterial) && usesStats)
                    continue;

                bool generated = usesFloor && property.name is nameof(TsitskiProBuilderFloorPlan.path)
                    or nameof(TsitskiProBuilderFloorPlan.pathRadii) or nameof(TsitskiProBuilderFloorPlan.closed);
                if (TsitskiInspector.HiddenByCondition(property))
                    continue;

                headers.BeforePropertyField(property);
                using (new EditorGUI.DisabledScope(generated))
                    EditorGUILayout.PropertyField(property, true);
            }

            serializedObject.ApplyModifiedProperties();

            if (!serializedObject.isEditingMultipleObjects)
                DrawRemoved((TsitskiProBuilderFloorPlan)target);

            using (new EditorGUILayout.HorizontalScope()) {
                if (!serializedObject.isEditingMultipleObjects) {
                    TsitskiProBuilderFloorPlan plan = (TsitskiProBuilderFloorPlan)target;
                    if (GUILayout.Button("Add Interior Wall"))
                        AddInteriorWall(plan);
                    if (!plan.stats && GUILayout.Button("Save As Floor Plan Stats…"))
                        SaveStats(plan);
                    if (plan.stats && GUILayout.Button("Copy Stats Into Floor Plan")) {
                        Undo.RecordObject(plan, "Copy Floor Plan Stats");
                        if (plan.stats.storeHeight)
                            plan.height = plan.stats.height;
                        if (plan.stats.storeThickness)
                            plan.thickness = plan.stats.thickness;
                        plan.alignment = plan.stats.alignment;
                        plan.wallsAroundHoles = plan.stats.wallsAroundHoles;
                        plan.squareCorners = plan.stats.squareCorners;
                        plan.loopCutStep = plan.stats.loopCutStep;
                        plan.verticalLoopCutStep = plan.stats.verticalLoopCutStep;
                        plan.applyCutsToProBuilderMesh = plan.stats.applyCutsToProBuilderMesh;
                        plan.bevelCuts = plan.stats.bevelCuts;
                        plan.roofStats = plan.stats.roofStats;
                        plan.polygonRoofStats = plan.stats.polygonRoofStats;
                        plan.insideMaterial = plan.stats.insideMaterial;
                        plan.outsideMaterial = plan.stats.outsideMaterial;
                        plan.layers = plan.stats.layers.Select(c => c?.Copy()).ToList();
                        plan.stats = null;
                        plan.Rebuild();
                    }
                }

                if (GUILayout.Button("Rebuild"))
                    foreach (TsitskiProBuilderFloorPlan plan in targets.Cast<TsitskiProBuilderFloorPlan>())
                        plan.Rebuild();
                GeneratorBake.Button(targets);
            }
        }

        private static void DrawRemoved(TsitskiProBuilderFloorPlan plan) {
            if (plan.removedParts.Count == 0)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(new GUIContent("Removed Layers", "Generated trims, arrays and roofs deleted from this floor plan. They stay deleted on rebuild without changing the stats."), EditorStyles.boldLabel);
            List<TsitskiPathLayer> layers = plan.activeLayers;
            foreach (string key in plan.removedParts.OrderBy(k => k, System.StringComparer.Ordinal).ToList()) {
                using (new EditorGUILayout.HorizontalScope()) {
                    EditorGUILayout.LabelField(TsitskiProBuilderFloorPlan.DescribeKey(key, layers));
                    if (!GUILayout.Button("Restore", GUILayout.Width(70f)))
                        continue;

                    Undo.RecordObject(plan, "Restore Floor Plan Layer");
                    plan.removedParts.Remove(key);
                    plan.Rebuild();
                    GUIUtility.ExitGUI();
                }
            }

            if (GUILayout.Button("Restore All")) {
                Undo.RecordObject(plan, "Restore Floor Plan Layers");
                plan.removedParts.Clear();
                plan.Rebuild();
            }
        }

        private static float WallBase(TsitskiProBuilderFloorPlan plan) => plan.path is { Count: > 0 } ? plan.path[0].y : 0f;

        private static void EditWalls(TsitskiProBuilderFloorPlan plan, string undoName, System.Action change) {
            Undo.RecordObject(plan, undoName);
            change();
            UnityEditor.EditorUtility.SetDirty(plan);
            RebuildQueue.Run(plan, plan.Rebuild);
        }

        private void AddInteriorWall(TsitskiProBuilderFloorPlan plan) {
            List<Vector3> points = plan.path is { Count: > 0 } ? plan.path : new List<Vector3> { Vector3.zero };
            float minX = points.Min(p => p.x), maxX = points.Max(p => p.x);
            float minZ = points.Min(p => p.z), maxZ = points.Max(p => p.z);
            float y = WallBase(plan), x = (minX + maxX) * 0.5f, z = (minZ + maxZ) * 0.5f;

            FloorPlanWall wall = new() { path = new List<Vector3> { new(x - 1f, y, z), new(x + 1f, y, z) } };
            EditWalls(plan, "Add Interior Wall", () => plan.interiorWalls.Add(wall));
            WallHandles(plan.interiorWalls.Count - 1).SelectAll(wall.path.Count);
            SceneView.RepaintAll();
        }

        private static void SaveStats(TsitskiProBuilderFloorPlan plan) {
            string path = StatsSavePanel.Show("Save Floor Plan Stats", "Floor Plan Stats",
                "Save this floor plan's settings as a reusable Floor Plan Stats asset.");
            if (string.IsNullOrEmpty(path))
                return;

            TsitskiProBuilderFloorPlanStats asset = CreateInstance<TsitskiProBuilderFloorPlanStats>();
            asset.height = plan.height;
            asset.thickness = plan.thickness;
            asset.alignment = plan.alignment;
            asset.wallsAroundHoles = plan.wallsAroundHoles;
            asset.squareCorners = plan.squareCorners;
            asset.loopCutStep = plan.loopCutStep;
            asset.verticalLoopCutStep = plan.verticalLoopCutStep;
            asset.applyCutsToProBuilderMesh = plan.applyCutsToProBuilderMesh;
            asset.bevelCuts = plan.bevelCuts;
            asset.roofStats = plan.roofStats;
            asset.polygonRoofStats = plan.polygonRoofStats;
            asset.insideMaterial = plan.insideMaterial;
            asset.outsideMaterial = plan.outsideMaterial;
            asset.layers = plan.layers.Select(c => c?.Copy()).ToList();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();

            Undo.RecordObject(plan, "Assign Floor Plan Stats");
            plan.stats = asset;
            UnityEditor.EditorUtility.SetDirty(plan);
        }

        private void OnSceneGUI() {
            TsitskiProBuilderFloorPlan plan = (TsitskiProBuilderFloorPlan)target;
            bool single = plan && plan.path != null && UnityEditor.Selection.gameObjects.Length == 1;
            bool editing = single && !plan.floor;

            if (plan && plan.floor && plan.path is { Count: > 1 })
                DrawGeneratedPath(plan);

            if (plan && plan.path is { Count: > 0 } && UnityEditor.Selection.gameObjects.Length == 1) {
                using (new Handles.DrawingScope(Color.white, plan.transform.localToWorldMatrix)) {
                    if (!plan.uniformHeight) {
                        if (PointHeightHandles(plan))
                            return;
                    }
                    else {
                    float height = plan.activeHeight;
                    IHeightOwner owner = plan;
                    if (SliderHandles.Length(plan.path[0], Vector3.up, ref height, HandleTheme.Secondary)) {
                        Undo.RecordObject(owner.heightHolder, "Floor Plan Height");
                        owner.ownerHeight = Mathf.Max(0.01f, height);
                        UnityEditor.EditorUtility.SetDirty(owner.heightHolder);
                        RebuildQueue.Run(owner.heightHolder, owner.ApplyHeight);
                        return;
                    }
                    }
                }
            }

            if (!single) {
                foreach (PathPointHandles handles in allHandles)
                    handles.selected.Clear();
                UnityEditor.Tools.hidden = false;
                SetSuspended(plan, false);
                return;
            }

            if (!editing)
                _path.selected.Clear();

            if (anySelected)
                SetSuspended(plan, true);

            DoWallClipboard(plan);

            List<FloorPlanWall> walls = plan.interiorWalls;
            if (_walls.Count > walls.Count)
                _walls.RemoveRange(walls.Count, _walls.Count - walls.Count);

            using (new Handles.DrawingScope(Color.white, plan.transform.localToWorldMatrix)) {
                bool wallSelected = Enumerable.Range(0, walls.Count).Any(i => WallHandles(i).selected.Count > 0);
                if (!wallSelected && DoWalls(plan, walls.Count))
                    return;

                if (editing) {
                    bool perPoint = !plan.uniformHeight;
                    if (perPoint)
                        plan.SyncPointHeights();
                    PathEdit edit = _path.Do(plan.path, plan.pathRadii, plan.closed, plan.transform.rotation, null, perPoint ? plan.pointHeights : null);
                    if (edit != null) {
                        Undo.RecordObject(plan, $"{edit.undoName} (Floor Plan)");
                        plan.path = edit.points;
                        plan.pathRadii = edit.radii;
                        if (perPoint && edit.values != null)
                            plan.pointHeights = FillNewHeights(edit.values, plan.activeHeight, plan.closed);
                        SetSuspended(plan, anySelected);
                        RebuildQueue.Run(plan, plan.Rebuild);
                        return;
                    }
                }

                if (wallSelected && DoWalls(plan, walls.Count))
                    return;

                if (SceneRectSelection.Handle(RectSelectHash, ref _rectStart, ref _rectEnd, out Rect rect)) {
                    SceneRectSelection.ClearIfReplacing(allHandles);
                    if (!(editing && _path.SelectInRect(rect, plan.path)))
                        for (int index = 0; index < walls.Count; index++)
                            if (walls[index]?.path != null && WallHandles(index).SelectInRect(rect, walls[index].path))
                                break;
                }
            }

            UnityEditor.Tools.hidden = anySelected;
            SetSuspended(plan, UnityEditor.Tools.hidden);
        }

        private bool DoWalls(TsitskiProBuilderFloorPlan plan, int count) {
            foreach (int index in Enumerable.Range(0, count).OrderBy(i => WallHandles(i).selected.Count > 0))
                if (DoWall(plan, index))
                    return true;

            return false;
        }

        private bool DoWall(TsitskiProBuilderFloorPlan plan, int index) {
            FloorPlanWall wall = plan.interiorWalls[index];
            if (wall?.path is not { Count: > 0 })
                return false;

            PathEdit edit = WallHandles(index).Do(wall.path, wall.pathRadii, wall.closed, plan.transform.rotation);
            if (edit == null)
                return false;

            if (edit.deletePath) {
                EditWalls(plan, "Delete Interior Wall", () => plan.interiorWalls.RemoveAt(index));
                _walls.RemoveAt(index);
                return true;
            }

            float y = WallBase(plan);
            SetSuspended(plan, true);
            EditWalls(plan, $"{edit.undoName} (Interior Wall)", () => {
                wall.path = edit.points.Select(p => new Vector3(p.x, y, p.z)).ToList();
                wall.pathRadii = edit.radii;
            });
            return true;
        }

        private void DoWallClipboard(TsitskiProBuilderFloorPlan plan) {
            Event e = Event.current;
            bool execute = e.type == EventType.ExecuteCommand;
            if (!execute && e.type != EventType.ValidateCommand)
                return;

            List<FloorPlanWall> walls = plan.interiorWalls;
            if (PointClipboard.IsCopy(e)) {
                for (int index = 0; index < walls.Count; index++) {
                    int selected = WallHandles(index).selected.Count;
                    if (walls[index]?.path == null || selected == 0 || selected != walls[index].path.Count)
                        continue;

                    e.Use();
                    if (execute)
                        PointClipboard.CopyPath(walls[index].path, walls[index].Copy());
                    return;
                }
                return;
            }

            if (!PointClipboard.IsPaste(e) || !PointClipboard.HasPath<FloorPlanWall>())
                return;

            e.Use();
            if (!execute)
                return;

            FloorPlanWall pasted = PointClipboard.PastePath<FloorPlanWall>();
            if (pasted?.path is not { Count: >= 2 })
                return;

            float y = WallBase(plan);
            pasted.path = pasted.path.Select(p => new Vector3(p.x, y, p.z)).ToList();
            EditWalls(plan, "Paste Interior Wall", () => plan.interiorWalls.Add(pasted));
            WallHandles(walls.Count - 1).SelectAll(pasted.path.Count);
        }

        private bool PointHeightHandles(TsitskiProBuilderFloorPlan plan) {
            foreach (int i in _path.selected.Where(i => i < plan.path.Count).ToList()) {
                float height = plan.PointHeight(i);
                if (!SliderHandles.Length(plan.path[i], Vector3.up, ref height, HandleTheme.Secondary))
                    continue;

                List<int> indices = _path.selected.ToList();
                Undo.RecordObject(plan, "Floor Plan Point Height");
                plan.SyncPointHeights();
                foreach (int k in indices.Where(k => k < plan.pointHeights.Count))
                    plan.pointHeights[k] = Mathf.Max(0.01f, height);
                UnityEditor.EditorUtility.SetDirty(plan);
                RebuildQueue.Run(plan, plan.Rebuild);
                return true;
            }

            return false;
        }

        private static List<float> FillNewHeights(List<float> heights, float fallback, bool closed) {
            List<float> result = new(heights);
            for (int i = 0; i < result.Count; i++) {
                if (result[i] > 0f)
                    continue;
                int count = heights.Count;
                float previous = i > 0 || closed ? heights[(i - 1 + count) % count] : 0f;
                float next = i + 1 < count || closed ? heights[(i + 1) % count] : 0f;
                result[i] = previous > 0f && next > 0f ? (previous + next) * 0.5f : Mathf.Max(previous, next, fallback);
            }

            return result;
        }

        private static void DrawGeneratedPath(TsitskiProBuilderFloorPlan plan) {
            if (Event.current.type != EventType.Repaint)
                return;

            using (new Handles.DrawingScope(HandleTheme.Path, plan.transform.localToWorldMatrix)) {
                List<Vector3> points = plan.path;
                Vector3[] line = plan.closed ? points.Append(points[0]).ToArray() : points.ToArray();
                Handles.DrawAAPolyLine(3f, line);
                foreach (Vector3 point in points)
                    Handles.DotHandleCap(0, point, Quaternion.identity, UnityEditor.HandleUtility.GetHandleSize(point) * 0.04f, EventType.Repaint);
            }
        }
    }

    [CustomEditor(typeof(TsitskiProBuilderFloorPlanStats))]
    public class TsitskiProBuilderFloorPlanStatsEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            DrawDefaultInspector();
        }
    }

    [InitializeOnLoad]
    internal static class ProBuilderFloorPlanWatcher {
        static ProBuilderFloorPlanWatcher() {
            ProBuilderEditor.afterMeshModification += FloorsChanged;
            EditorMeshUtility.meshOptimized += (mesh, _) => FloorsChanged(new[] { mesh });
            TsitskiProBuilderPolygon.Rebuilt += mesh => FloorsChanged(new[] { mesh });
            Undo.undoRedoPerformed += RebuildAll;
        }

        private static void FloorsChanged(IEnumerable<ProBuilderMesh> meshes) {
            HashSet<ProBuilderMesh> changed = new(meshes.Where(m => m));
            foreach (TsitskiProBuilderFloorPlan plan in TsitskiProBuilderFloorPlan.All.ToArray())
                if (plan && changed.Contains(plan.floor))
                    plan.QueueRebuild();
        }

        private static void RebuildAll() {
            foreach (TsitskiProBuilderFloorPlan plan in TsitskiProBuilderFloorPlan.All.ToArray())
                if (plan)
                    RebuildQueue.Queue(plan, plan.Rebuild, true);
        }
    }
}
