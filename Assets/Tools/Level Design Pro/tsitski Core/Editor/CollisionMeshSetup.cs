using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Tsitski.Core {
    // Mirrors Player Settings > Prebake Collision Meshes into the tsitski settings: asked once after install, then the
    // settings window bool changes the project setting. Unity versions without the project setting (6000.6+ flag each
    // mesh instead, see PreBakeCollisionMeshes) hide it.
    [InitializeOnLoad]
    internal static class CollisionMeshSetup {
        private const string PromptTitle = "tsitski Tools";

        private static readonly PropertyInfo BakeProperty =
            typeof(PlayerSettings).GetProperty("bakeCollisionMeshes", BindingFlags.Static | BindingFlags.Public);

        public static bool Available => BakeProperty is { CanRead: true, CanWrite: true };

        public static bool ProjectPrebakes => Available && BakeProperty.GetValue(null) is true;

        static CollisionMeshSetup() {
            TsitskiSettingsWindow.SettingsChanged += ApplyToProject;

            if (!Application.isBatchMode)
                EditorApplication.update += PromptWhenIdle;
        }

        private static void PromptWhenIdle() {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            EditorApplication.update -= PromptWhenIdle;

            TsitskiSettings settings = TsitskiSettings.Instance;
            if (!settings || !Available)
                return;

            if (settings.askedAboutPrebakeCollisionMeshes) {
                if (settings.prebakeCollisionMeshes != ProjectPrebakes) {
                    settings.prebakeCollisionMeshes = ProjectPrebakes;
                    Save(settings);
                }

                return;
            }

            bool prebake = ProjectPrebakes || EditorUtility.DisplayDialog(PromptTitle,
                "Player Settings > Prebake Collision Meshes is off in this project.\n\n" +
                "tsitski generators build their meshes in code. Without prebaking, their mesh colliders are cooked " +
                "when a scene loads, which is slower, and colliders on objects marked Batching Static can end up " +
                "missing in builds.\n\n" +
                "Turn on Prebake Collision Meshes? (Recommended)\n\n" +
                "You can change this later in Tools > tsitski > Settings.",
                "Turn It On", "Leave It Off");

            settings.askedAboutPrebakeCollisionMeshes = true;
            settings.prebakeCollisionMeshes = prebake;
            Save(settings);
            ApplyToProject();
        }

        private static void ApplyToProject() {
            TsitskiSettings settings = TsitskiSettings.Instance;
            if (!settings || !Available || !settings.askedAboutPrebakeCollisionMeshes)
                return;

            if (ProjectPrebakes != settings.prebakeCollisionMeshes)
                BakeProperty.SetValue(null, settings.prebakeCollisionMeshes);
        }

        private static void Save(TsitskiSettings settings) {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }
    }

    // When collision meshes aren't prebaked, a mesh collider sharing its mesh with a statically batched renderer can
    // lose its collision in builds (the renderer's mesh is merged into the batch). Give those colliders their own
    // positions-and-triangles copy in the built scene, which the batching never touches.
    internal class CollisionMeshBuildFix : IProcessSceneWithReport {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report) {
            if (report == null || !CollisionMeshSetup.Available || CollisionMeshSetup.ProjectPrebakes)
                return;

            Dictionary<Mesh, Mesh> copies = new();
            List<MeshCollider> colliders = new();

            foreach (GameObject root in scene.GetRootGameObjects()) {
                root.GetComponentsInChildren(true, colliders);

                foreach (MeshCollider meshCollider in colliders) {
                    Mesh mesh = meshCollider.sharedMesh;

                    if (!mesh || !SharesBatchedMesh(meshCollider, mesh) || IsImportedModelMesh(mesh))
                        continue;

                    if (!copies.TryGetValue(mesh, out Mesh copy)) {
                        copy = CollisionCopy(mesh);
                        copies[mesh] = copy;
                    }

                    meshCollider.sharedMesh = copy;
                }
            }

            if (copies.Count > 0)
                Debug.Log($"tsitski: gave {copies.Count} mesh collider mesh(es) in '{scene.name}' their own collision copy, " +
                          "because Prebake Collision Meshes is off and they share a Batching Static renderer's mesh.");
        }

        private static bool SharesBatchedMesh(MeshCollider meshCollider, Mesh mesh) {
            GameObject gameObject = meshCollider.gameObject;

            return GameObjectUtility.AreStaticEditorFlagsSet(gameObject, StaticEditorFlags.BatchingStatic) &&
                   gameObject.TryGetComponent(out MeshRenderer _) &&
                   gameObject.TryGetComponent(out MeshFilter meshFilter) && meshFilter.sharedMesh == mesh;
        }

        private static Mesh CollisionCopy(Mesh source) {
            Mesh copy = new() { name = $"{source.name} Collision", indexFormat = source.indexFormat };
            copy.SetVertices(source.vertices);

            List<int> triangles = new();
            for (int i = 0; i < source.subMeshCount; i++) {
                if (source.GetTopology(i) == MeshTopology.Triangles)
                    triangles.AddRange(source.GetTriangles(i));
            }

            if (triangles.Count > 65535 && copy.indexFormat == IndexFormat.UInt16)
                copy.indexFormat = IndexFormat.UInt32;

            copy.SetTriangles(triangles, 0);
            copy.RecalculateBounds();
            return copy;
        }

        private static bool IsImportedModelMesh(Mesh mesh) {
            string path = AssetDatabase.GetAssetPath(mesh);
            return !string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is ModelImporter;
        }
    }

    internal class ProjectSetupSettingsSection : TsitskiSettingsSection {
        public override string header => "Project Setup";
        public override int order => 1;

        public override string[] properties => CollisionMeshSetup.Available
            ? new[] { nameof(TsitskiSettings.prebakeCollisionMeshes) }
            : new string[0];
    }
}
