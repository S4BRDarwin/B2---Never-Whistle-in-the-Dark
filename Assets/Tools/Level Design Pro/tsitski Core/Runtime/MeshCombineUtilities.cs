using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tsitski.Core {
    // Shared implementation of the "group instances by material, combine into one mesh with
    // a submesh per material" pattern used by decals, fences and rope hanging objects.
    public static class MeshCombineUtilities {
        // Grouped by name rather than reference so per model material instances that are
        // really the same material (duplicated on import, or a runtime "(Instance)" copy)
        // collapse into a single submesh instead of one slot each.
        public static string GetMaterialKey(Material material) {
            if (!material)
                return string.Empty;

            return material.name.Replace(" (Instance)", "");
        }

        public static void AddCombineInstance(this Dictionary<string, MaterialCombineGroup> groups, Material material,
            Mesh mesh, int subMeshIndex, Matrix4x4 transform) {
            if (!mesh)
                return;

            string key = GetMaterialKey(material);

            if (!groups.TryGetValue(key, out MaterialCombineGroup group)) {
                group = new MaterialCombineGroup(material);
                groups[key] = group;
            }

            group.combineInstances.Add(new CombineInstance {
                mesh = mesh,
                subMeshIndex = subMeshIndex,
                transform = transform
            });
        }

        // Adds every mesh under source, flattening its hierarchy into placement so children
        // keep their offsets from the root. includeInactive matters for prefab assets: they
        // aren't in a scene, so everything in them reports activeInHierarchy false and the
        // default search finds nothing.
        public static void AddMeshes(this Dictionary<string, MaterialCombineGroup> groups, GameObject source,
            Matrix4x4 placement, bool includeInactive = true) {
            if (!source)
                return;

            Matrix4x4 sourceWorldToLocal = source.transform.worldToLocalMatrix;

            foreach (MeshFilter meshFilter in source.GetComponentsInChildren<MeshFilter>(includeInactive)) {
                Mesh mesh = meshFilter.sharedMesh;

                if (!mesh || !meshFilter.TryGetComponent(out MeshRenderer meshRenderer))
                    continue;

                Material[] materials = meshRenderer.sharedMaterials;

                if (materials.Length == 0)
                    continue;

                Matrix4x4 transform = placement * sourceWorldToLocal * meshFilter.transform.localToWorldMatrix;

                for (int subMesh = 0; subMesh < mesh.subMeshCount; subMesh++)
                    groups.AddCombineInstance(materials[Mathf.Min(subMesh, materials.Length - 1)], mesh, subMesh, transform);
            }
        }

        // For callers that already accumulate straight against the Material. Materials that
        // share a key still collapse together, so the result matches the grouped path.
        public static Mesh CombineByMaterial(this Dictionary<Material, List<CombineInstance>> instancesByMaterial,
            out Material[] materials, string meshName = "Combined Mesh", bool hasLightmapData = false, bool useMeshLods = true) {
            Dictionary<string, MaterialCombineGroup> groups = new();

            foreach (KeyValuePair<Material, List<CombineInstance>> pair in instancesByMaterial) {
                string key = GetMaterialKey(pair.Key);

                if (!groups.TryGetValue(key, out MaterialCombineGroup group)) {
                    group = new MaterialCombineGroup(pair.Key);
                    groups[key] = group;
                }

                group.combineInstances.AddRange(pair.Value);
            }

            return groups.CombineByMaterial(out materials, meshName, hasLightmapData, useMeshLods);
        }

        // Two passes: merge each material's instances into one mesh, then merge those so each
        // becomes a submesh of the result, lining up with the returned material array.
        public static Mesh CombineByMaterial(this Dictionary<string, MaterialCombineGroup> groups,
            out Material[] materials, string meshName = "Combined Mesh", bool hasLightmapData = false, bool useMeshLods = true) {
            List<CombineInstance> subMeshes = new();
            List<Material> subMeshMaterials = new();
            List<MaterialCombineGroup> keptGroups = new();

            foreach (MaterialCombineGroup group in groups.Values) {
                Mesh subMesh = new Mesh { indexFormat = IndexFormat.UInt32 };
                subMesh.CombineMeshes(group.combineInstances.ToArray(), true, true, hasLightmapData);

                //a group that combines to nothing would leave materials.Length ahead of the
                //final subMeshCount, which makes the renderer warn about missing materials
                if (subMesh.vertexCount == 0) {
                    CoreUtility.SafeDestroy(subMesh);
                    continue;
                }

                subMeshes.Add(new CombineInstance { mesh = subMesh, transform = Matrix4x4.identity });
                subMeshMaterials.Add(group.material);
                keptGroups.Add(group);
            }

            Mesh combinedMesh = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
            combinedMesh.CombineMeshes(subMeshes.ToArray(), false, false);
            combinedMesh.RecalculateBounds();

            if (useMeshLods)
                CombinedMeshLods.Apply(combinedMesh, keptGroups, subMeshes, hasLightmapData);

            //the per material meshes were only scratch space for the second pass
            foreach (CombineInstance subMesh in subMeshes)
                CoreUtility.SafeDestroy(subMesh.mesh);

            materials = subMeshMaterials.ToArray();

            return combinedMesh;
        }
    }

    public class MaterialCombineGroup {
        public readonly Material material;
        public readonly List<CombineInstance> combineInstances = new();

        public MaterialCombineGroup(Material material) {
            this.material = material;
        }
    }
}
