using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tsitski.Core {
    public static class CoreUtility {
        public static void SafeDestroy(Object obj) {
            if (!obj)
                return;

            if (Application.isPlaying)
                Object.Destroy(obj);
            else
                Object.DestroyImmediate(obj);
        }

        public static T GetOrAdd<T>(GameObject gameObject) where T : Component =>
            gameObject.TryGetComponent(out T component) ? component : gameObject.AddComponent<T>();

        public static Matrix4x4 PrefabRoot(GameObject piece) =>
            piece ? Matrix4x4.TRS(Vector3.zero, piece.transform.localRotation, piece.transform.localScale) : Matrix4x4.identity;

#if UNITY_EDITOR
        public static void EnableMeshReadWrite(Mesh mesh) {
            if (!mesh)
                return;

            string assetPath = AssetDatabase.GetAssetPath(mesh);
            if (string.IsNullOrEmpty(assetPath) || AssetImporter.GetAtPath(assetPath) is not ModelImporter importer || importer.isReadable)
                return;

            importer.isReadable = true;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }
#endif

        public static void MakeReadable(GameObject piece) {
#if UNITY_EDITOR
            if (!piece)
                return;

            foreach (MeshFilter meshFilter in piece.GetComponentsInChildren<MeshFilter>(true))
                if (PrefabUtility.IsPartOfAnyPrefab(meshFilter.gameObject) || EditorUtility.IsPersistent(meshFilter))
                    EnableMeshReadWrite(meshFilter.sharedMesh);
#endif
        }
    }
}
