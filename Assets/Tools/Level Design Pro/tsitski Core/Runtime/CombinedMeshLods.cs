using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Tsitski.Core {
#if UNITY_6000_2_OR_NEWER
    public static class CombinedMeshLods {
        private const MeshUpdateFlags Flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;

        public static int Levels(Mesh mesh) => mesh && mesh.isReadable ? Mathf.Max(1, mesh.lodCount) : 1;

        public static void Apply(Mesh combined, List<MaterialCombineGroup> groups, List<CombineInstance> subMeshes,
            bool hasLightmapData) {
            int lodCount = LodCount(groups);

            if (lodCount <= 1 || groups.Count != subMeshes.Count || combined.subMeshCount != subMeshes.Count)
                return;

            using LevelMeshCache cache = new();
            List<int> indices = new();
            List<MeshLodRange[]> ranges = new();
            List<SubMeshDescriptor> descriptors = new();
            int vertexOffset = 0;

            for (int g = 0; g < groups.Count; g++) {
                Mesh lod0 = subMeshes[g].mesh;
                int start = indices.Count;
                MeshLodRange[] groupRanges = new MeshLodRange[lodCount];
                MeshLodRange previous = default;

                for (int level = 0; level < lodCount; level++) {
                    int[] levelIndices = level == 0 ? lod0.GetIndices(0)
                        : ChangesAt(groups[g], level) ? CombineLevel(groups[g], level, lod0.vertexCount, hasLightmapData, cache)
                        : null;

                    if (levelIndices != null) {
                        previous = new MeshLodRange((uint)(indices.Count - start), (uint)levelIndices.Length);
                        foreach (int index in levelIndices)
                            indices.Add(index + vertexOffset);
                    }

                    groupRanges[level] = previous;
                }

                descriptors.Add(new SubMeshDescriptor(start, indices.Count - start));
                ranges.Add(groupRanges);
                vertexOffset += lod0.vertexCount;
            }

            if (vertexOffset != combined.vertexCount)
                return;

            combined.SetIndexBufferParams(indices.Count, IndexFormat.UInt32);
            combined.SetIndexBufferData(indices, 0, 0, indices.Count, Flags);
            combined.SetSubMeshes(descriptors, MeshUpdateFlags.DontValidateIndices);
            combined.lodCount = lodCount;

            for (int g = 0; g < descriptors.Count; g++)
                if (combined.GetSubMesh(g).indexCount != descriptors[g].indexCount)
                    combined.SetSubMesh(g, descriptors[g], MeshUpdateFlags.DontValidateIndices);

            for (int g = 0; g < ranges.Count; g++)
                combined.SetLods(ranges[g], g, Flags);

            combined.RecalculateBounds();
            ApplySelectionCurve(combined, groups);
        }

        public static void CopyTriangles(Mesh source, Mesh destination) {
            if (Levels(source) <= 1 || source.subMeshCount != 1) {
                destination.triangles = source.triangles;
                return;
            }

            int[] all = ReadIndices(source);
            SubMeshDescriptor original = source.GetSubMesh(0);
            destination.indexFormat = IndexFormat.UInt32;
            destination.SetIndexBufferParams(all.Length, IndexFormat.UInt32);
            destination.SetIndexBufferData(all, 0, 0, all.Length, Flags);
            destination.subMeshCount = 1;
            destination.SetSubMesh(0, new SubMeshDescriptor(original.indexStart, original.indexCount, original.topology) {
                baseVertex = original.baseVertex
            }, MeshUpdateFlags.DontValidateIndices);
            destination.lodCount = source.lodCount;

            MeshLodRange[] ranges = new MeshLodRange[source.lodCount];
            for (int level = 0; level < ranges.Length; level++)
                ranges[level] = source.GetLod(0, level);

            destination.SetLods(ranges, 0, Flags);
            destination.lodSelectionCurve = source.lodSelectionCurve;
        }

        private static int[] ReadIndices(Mesh source) {
            using Mesh.MeshDataArray data = Mesh.AcquireReadOnlyMeshData(source);
            Mesh.MeshData meshData = data[0];

            if (meshData.indexFormat != IndexFormat.UInt16)
                return meshData.GetIndexData<int>().ToArray();

            Unity.Collections.NativeArray<ushort> shorts = meshData.GetIndexData<ushort>();
            int[] all = new int[shorts.Length];
            for (int i = 0; i < shorts.Length; i++)
                all[i] = shorts[i];
            return all;
        }

        private static int LodCount(List<MaterialCombineGroup> groups) {
            int count = 1;

            foreach (MaterialCombineGroup group in groups)
            foreach (CombineInstance instance in group.combineInstances)
                count = Mathf.Max(count, Levels(instance.mesh));

            return count;
        }

        private static bool ChangesAt(MaterialCombineGroup group, int level) {
            foreach (CombineInstance instance in group.combineInstances)
                if (Levels(instance.mesh) > level)
                    return true;

            return false;
        }

        private static int[] CombineLevel(MaterialCombineGroup group, int level, int vertexCount, bool hasLightmapData,
            LevelMeshCache cache) {
            CombineInstance[] instances = group.combineInstances.ToArray();

            for (int i = 0; i < instances.Length; i++)
                instances[i].mesh = cache.Get(instances[i].mesh, level);

            Mesh mesh = new Mesh { indexFormat = IndexFormat.UInt32 };

            try {
                mesh.CombineMeshes(instances, true, true, hasLightmapData);
                return mesh.vertexCount == vertexCount ? mesh.GetIndices(0) : null;
            }
            finally {
                CoreUtility.SafeDestroy(mesh);
            }
        }

        private static void ApplySelectionCurve(Mesh combined, List<MaterialCombineGroup> groups) {
            float size = combined.bounds.size.magnitude;
            float slope = 0, bias = 0, weight = 0;

            foreach (MaterialCombineGroup group in groups)
            foreach (CombineInstance instance in group.combineInstances) {
                Mesh mesh = instance.mesh;

                if (Levels(mesh) <= 1)
                    continue;

                float pieceSize = mesh.bounds.size.magnitude * Mathf.Pow(Mathf.Abs(instance.transform.determinant), 1f / 3f);

                if (pieceSize <= 0 || size <= 0)
                    continue;

                float w = mesh.GetIndexCount(Mathf.Clamp(instance.subMeshIndex, 0, mesh.subMeshCount - 1));
                Mesh.LodSelectionCurve curve = mesh.lodSelectionCurve;
                slope += curve.lodSlope * w;
                bias += (curve.lodBias + curve.lodSlope * Mathf.Log(size / pieceSize, 2f)) * w;
                weight += w;
            }

            if (weight > 0)
                combined.lodSelectionCurve = new Mesh.LodSelectionCurve(slope / weight, bias / weight);
        }

        private class LevelMeshCache : IDisposable {
            private readonly Dictionary<Mesh, Mesh[]> levels = new();

            public Mesh Get(Mesh source, int level) {
                int count = Levels(source);

                if (count <= 1 || level <= 0)
                    return source;

                if (!levels.TryGetValue(source, out Mesh[] meshes))
                    levels[source] = meshes = Build(source, count);

                return meshes[Mathf.Min(level, count - 1)];
            }

            private static Mesh[] Build(Mesh source, int count) {
                Mesh[] meshes = new Mesh[count];
                meshes[0] = source;
                int[] all = ReadIndices(source);

                for (int level = 1; level < count; level++) {
                    Mesh mesh = Object.Instantiate(source);
                    mesh.hideFlags = HideFlags.HideAndDontSave;
                    mesh.lodCount = 1;

                    List<int> indices = new();
                    SubMeshDescriptor[] descriptors = new SubMeshDescriptor[source.subMeshCount];

                    for (int s = 0; s < source.subMeshCount; s++) {
                        SubMeshDescriptor original = source.GetSubMesh(s);
                        MeshLodRange range = source.GetLod(s, level);
                        int start = indices.Count;

                        for (int i = 0; i < range.indexCount; i++)
                            indices.Add(all[original.indexStart + range.indexStart + i]);

                        descriptors[s] = new SubMeshDescriptor(start, indices.Count - start, original.topology) {
                            baseVertex = original.baseVertex,
                            firstVertex = original.firstVertex,
                            vertexCount = original.vertexCount,
                            bounds = original.bounds
                        };
                    }

                    mesh.SetIndexBufferParams(indices.Count, IndexFormat.UInt32);
                    mesh.SetIndexBufferData(indices, 0, 0, indices.Count, Flags);
                    mesh.subMeshCount = descriptors.Length;

                    for (int s = 0; s < descriptors.Length; s++)
                        mesh.SetSubMesh(s, descriptors[s], Flags);

                    meshes[level] = mesh;
                }

                return meshes;
            }

            public void Dispose() {
                foreach (Mesh[] meshes in levels.Values)
                    for (int i = 1; i < meshes.Length; i++)
                        CoreUtility.SafeDestroy(meshes[i]);

                levels.Clear();
            }
        }
    }

#else
    public static class CombinedMeshLods {
        public static int Levels(Mesh mesh) => 1;

        public static void Apply(Mesh combined, List<MaterialCombineGroup> groups, List<CombineInstance> subMeshes,
            bool hasLightmapData) { }

        public static void CopyTriangles(Mesh source, Mesh destination) => destination.triangles = source.triangles;
    }
#endif
}
