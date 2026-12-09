#if UNITY_6000_6_OR_NEWER
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Tsitski.Core {
    // Meshes built in code (ProBuilder's pb_Mesh, generator meshes) never get Unity's per-mesh "pre-bake collision"
    // flag, so their MeshColliders are cooked at runtime and Unity warns about missing pre-baked collision data. Flag
    // them before scenes are saved (the build reads the saved scene) and before entering play mode. Meshes imported
    // from model files are left to their import settings.
    [InitializeOnLoad]
    internal static class PreBakeCollisionMeshes {
        static PreBakeCollisionMeshes() {
            EditorSceneManager.sceneSaving += (scene, _) => FlagScene(scene);
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.ExitingEditMode)
                    FlagOpenScenes();
            };
        }

        private static void FlagOpenScenes() {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                FlagScene(SceneManager.GetSceneAt(i));
        }

        private static void FlagScene(Scene scene) {
            if (!scene.isLoaded)
                return;

            HashSet<Mesh> flagged = new();
            List<MeshCollider> colliders = new();

            foreach (GameObject root in scene.GetRootGameObjects()) {
                root.GetComponentsInChildren(true, colliders);

                foreach (MeshCollider meshCollider in colliders)
                    Flag(meshCollider, flagged);
            }
        }

        private static void Flag(MeshCollider meshCollider, HashSet<Mesh> flagged) {
            Mesh mesh = meshCollider ? meshCollider.sharedMesh : null;

            if (!mesh || !flagged.Add(mesh) || IsImportedModelMesh(mesh))
                return;

            bool convex = meshCollider.convex;

            if (mesh.HasPreBakeCollisionMesh(convex))
                return;

            mesh.SetPreBakeCollisionMesh(convex, true);

            if (EditorUtility.IsPersistent(mesh))
                EditorUtility.SetDirty(mesh);
        }

        private static bool IsImportedModelMesh(Mesh mesh) {
            string path = AssetDatabase.GetAssetPath(mesh);

            return !string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is ModelImporter;
        }
    }
}
#endif
