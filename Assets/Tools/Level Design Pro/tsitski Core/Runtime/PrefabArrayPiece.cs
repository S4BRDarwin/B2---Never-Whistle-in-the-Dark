using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tsitski.Core {
    public class PrefabArrayPiece : ArrayPieceType {
        public override bool Accepts(Object piece) => piece is GameObject gameObject && gameObject.GetComponentInChildren<MeshFilter>(true);

        public override void Clear(TsitskiArray array) {
            if (!array.generatedMesh)
                return;

            if (array.TryGetComponent(out MeshFilter filter) && filter.sharedMesh == array.generatedMesh)
                filter.sharedMesh = null;
            if (array.TryGetComponent(out MeshCollider meshCollider) && meshCollider.sharedMesh == array.generatedMesh)
                meshCollider.sharedMesh = null;
            CoreUtility.SafeDestroy(array.generatedMesh);
            array.generatedMesh = null;
        }

        public override void Build(TsitskiArray array, List<ArrayPlacement> placements) =>
            BuildMerged(array, placements, new List<(GameObject, Matrix4x4)> { ((GameObject)array.activePiece, Matrix4x4.identity) });

        public static void BuildMerged(TsitskiArray array, List<ArrayPlacement> placements, List<(GameObject piece, Matrix4x4 matrix)> parts) {
            foreach ((GameObject part, _) in parts)
                CoreUtility.MakeReadable(part);

            Dictionary<string, MaterialCombineGroup> groups = new();
            foreach (ArrayPlacement placement in placements)
            foreach ((GameObject part, Matrix4x4 matrix) in parts)
                groups.AddMeshes(part, placement.matrix * matrix * CoreUtility.PrefabRoot(part));

            if (array.generatedMesh) {
                CoreUtility.SafeDestroy(array.generatedMesh);
                array.generatedMesh = null;
            }

            MeshFilter filter = CoreUtility.GetOrAdd<MeshFilter>(array.gameObject);
            MeshRenderer meshRenderer = CoreUtility.GetOrAdd<MeshRenderer>(array.gameObject);

            bool packed = LightmapUvUtilities.TryPackLightmapUvs(groups.Values.Select(group => group.combineInstances));
            array.generatedMesh = groups.CombineByMaterial(out Material[] materials, "Array", packed);
            filter.sharedMesh = array.generatedMesh;

            Material locked = array.activeMaterial;
            meshRenderer.sharedMaterials = locked ? Enumerable.Repeat(locked, materials.Length).ToArray() : materials;
            if (array.TryGetComponent(out MeshCollider meshCollider))
                meshCollider.sharedMesh = array.generatedMesh;

            LightmapUvUtilities.PrepareForBakedLighting(array.gameObject, meshRenderer, array.generatedMesh, packed);
        }
    }
}
