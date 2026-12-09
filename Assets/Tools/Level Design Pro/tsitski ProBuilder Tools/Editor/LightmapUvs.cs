using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tsitski.Core;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

namespace Tsitski.ProBuilderTools {
    [InitializeOnLoad]
    internal class LightmapUvs : ILightmapUvSource {
        private const string PromptTitle = "tsitski ProBuilder Tools";

        private static readonly HashSet<ProBuilderMesh> Stale = new();
        private static bool _unwrapping;

        static LightmapUvs() {
            LightmapUvUtilities.RegisterSource(new LightmapUvs());
            EditorMeshUtility.meshOptimized += (mesh, _) => MarkStale(mesh);
            Undo.undoRedoPerformed += () => {
                foreach (ProBuilderMesh mesh in Selection.GetFiltered<ProBuilderMesh>(SelectionMode.Editable))
                    MarkStale(mesh);
            };
            TsitskiSettingsWindow.SettingsChanged += SyncProBuilderPreference;

            if (!Application.isBatchMode)
                EditorApplication.update += PromptWhenIdle;
        }

        public bool Owns(MeshFilter meshFilter) => meshFilter.TryGetComponent(out ProBuilderMesh _);

        public bool TryGenerate(MeshFilter meshFilter) {
            if (!meshFilter.TryGetComponent(out ProBuilderMesh mesh))
                return false;

            if (TsitskiProBuilderCutTarget.IsResult(meshFilter))
                meshFilter.transform.parent.GetComponent<TsitskiProBuilderCutTarget>().GenerateLightmapUvs();
            else if (mesh.TryGetComponent(out TsitskiProBuilderStairs stairs))
                stairs.GenerateLightmapUvs();
            else if (mesh.TryGetComponent(out TsitskiProBuilderPath path))
                path.GenerateLightmapUvs();
            else
                Unwrap(mesh);
            return true;
        }

        public static bool Wanted(ProBuilderMesh mesh) =>
            mesh && GameObjectUtility.AreStaticEditorFlagsSet(mesh.gameObject, StaticEditorFlags.ContributeGI);

        public static bool Missing(ProBuilderMesh mesh) {
            if (!Wanted(mesh) || !mesh.TryGetComponent(out MeshFilter filter))
                return false;

            Mesh compiled = filter.sharedMesh;
            return compiled && compiled.vertexCount > 0 && !compiled.HasVertexAttribute(VertexAttribute.TexCoord1);
        }

        public static void ToMeshKeeping(ProBuilderMesh mesh) {
            Mesh before = mesh.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            List<Vector2> uv2 = new();
            if (before && before.HasVertexAttribute(VertexAttribute.TexCoord1))
                before.GetUVs(1, uv2);

            mesh.ToMesh();

            Mesh after = filter ? filter.sharedMesh : null;
            if (after && uv2.Count > 0 && uv2.Count == after.vertexCount)
                after.SetUVs(1, uv2);
        }

        public static int RegenerateMissing() {
            int regenerated = 0;
            foreach (ProBuilderMesh mesh in UnityCompat.FindAll<ProBuilderMesh>(true)) {
                if (!mesh.gameObject.scene.IsValid() || !Missing(mesh))
                    continue;

                Unwrap(mesh);
                EditorSceneManager.MarkSceneDirty(mesh.gameObject.scene);
                regenerated++;
            }

            return regenerated;
        }

        public static int RegenerateStale() {
            if (Stale.Count == 0)
                return 0;

            List<ProBuilderMesh> meshes = Stale.ToList();
            Stale.Clear();

            int regenerated = 0;
            foreach (ProBuilderMesh mesh in meshes) {
                if (!mesh || !mesh.gameObject.scene.IsValid() || !Wanted(mesh))
                    continue;

                Unwrap(mesh);
                EditorSceneManager.MarkSceneDirty(mesh.gameObject.scene);
                regenerated++;
            }

            return regenerated;
        }

        private static void Unwrap(ProBuilderMesh mesh) {
            _unwrapping = true;
            try {
                mesh.Optimize(true);
            }
            finally {
                _unwrapping = false;
            }
        }

        private static void MarkStale(ProBuilderMesh mesh) {
            if (_unwrapping || Application.isPlaying || !TsitskiSettings.ManageProBuilderLightmapUvs)
                return;

            if (Wanted(mesh) && !LightmapUvUtilities.OwnedByTsitski(mesh.gameObject))
                Stale.Add(mesh);
        }

        private static void PromptWhenIdle() {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            EditorApplication.update -= PromptWhenIdle;

            TsitskiSettings settings = TsitskiSettings.Instance;
            if (!settings)
                return;

            if (!settings.askedAboutProBuilderLightmapUvs) {
                bool manage = UnityEditor.EditorUtility.DisplayDialog(PromptTitle,
                    "tsitski generators make their own lightmap UVs. ProBuilder's Auto Lightmap UVs re-unwraps a mesh " +
                    "after every edit, which is slow on big meshes and can replace those UVs.\n\n" +
                    "Let tsitski handle ProBuilder lightmap UVs instead? Auto Lightmap UVs is turned off, and edited " +
                    "ProBuilder meshes marked Contribute GI get new lightmap UVs a moment after you stop editing, " +
                    "when the scene is saved and before play mode.\n\n" +
                    "You can change this later in Tools > tsitski > Settings.",
                    "Let tsitski Handle It", "Keep ProBuilder's");

                settings.askedAboutProBuilderLightmapUvs = true;
                settings.manageProBuilderLightmapUvs = manage;
                UnityEditor.EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssetIfDirty(settings);
            }

            SyncProBuilderPreference();
        }

        private static bool _managedLastSync;

        private static void SyncProBuilderPreference() {
            TsitskiSettings settings = TsitskiSettings.Instance;
            if (!settings || !settings.askedAboutProBuilderLightmapUvs)
                return;

            bool manage = settings.manageProBuilderLightmapUvs;
            bool wasManaged = _managedLastSync;
            _managedLastSync = manage;

            if (manage)
                SetProBuilderAutoUnwrap(false);
            else if (wasManaged)
                SetProBuilderAutoUnwrap(true);
        }

        private static void SetProBuilderAutoUnwrap(bool enabled) {
            Assembly assembly = typeof(ProBuilderEditor).Assembly;
            PropertyInfo property = assembly.GetType("UnityEditor.ProBuilder.Lightmapping")
                ?.GetProperty("autoUnwrapLightmapUV", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            if (property == null) {
                Debug.LogWarning($"{PromptTitle}: could not find ProBuilder's Auto Lightmap UVs setting. " +
                                 "Change it in Preferences > ProBuilder > Lightmapping.");
                return;
            }

            if (property.GetValue(null) is bool current && current == enabled)
                return;

            property.SetValue(null, enabled);
            assembly.GetType("UnityEditor.ProBuilder.ProBuilderSettings")
                ?.GetMethod("Save", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                ?.Invoke(null, null);
        }
    }

    internal class ProBuilderSettingsSection : TsitskiSettingsSection {
        public override string header => "ProBuilder";
        public override int order => 20;

        public override string[] properties => new[] {
            nameof(TsitskiSettings.manageProBuilderLightmapUvs),
        };
    }
}
