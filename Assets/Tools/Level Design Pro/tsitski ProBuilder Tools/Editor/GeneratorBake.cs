using System.Collections.Generic;
using System.Linq;
using Tsitski.Core;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEngine;
using UnityEngine.ProBuilder;

namespace Tsitski.ProBuilderTools {
    internal static class GeneratorBake {
        private const string GeneratorTooltip = "Remove the generator and keep its mesh as a plain ProBuilder mesh, with any cuts baked in.";
        private const string CutterTooltip = "Bake this cutter's holes permanently into every mesh it cuts, then delete the cutter. Generators it cuts are baked too.";

        public static void Button(Object[] targets) {
            if (!GUILayout.Button(new GUIContent("Bake", GeneratorTooltip)))
                return;
            Bake(targets.OfType<Component>().ToList());
            GUIUtility.ExitGUI();
        }

        public static void CutterButton(Object[] targets) {
            if (!GUILayout.Button(new GUIContent("Bake", CutterTooltip)))
                return;
            List<TsitskiProBuilderCutter> cutters = targets.OfType<TsitskiProBuilderCutter>().ToList();
            List<Component> generators = AffectedGenerators(cutters);

            if (generators.Count == 0 || ConfirmBakingGenerators(generators))
                BakeCutters(cutters, generators);

            GUIUtility.ExitGUI();
        }

        public static void Bake(List<Component> generators) {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Bake Generator");
            int group = Undo.GetCurrentGroup();

            BakeGenerators(generators, new HashSet<TsitskiProBuilderCutTarget>());

            Undo.CollapseUndoOperations(group);
        }

        private static void BakeGenerators(IEnumerable<Component> generators, HashSet<TsitskiProBuilderCutTarget> bakedTargets) {
            foreach (Component generator in generators) {
                if (!generator)
                    continue;

                if (generator.TryGetComponent(out TsitskiProBuilderCutTarget cuts) && bakedTargets.Add(cuts)) {
                    ProBuilderMesh baked = cuts.Bake();
                    if (baked)
                        baked.Optimize();
                }

                Undo.DestroyObjectImmediate(generator);
            }
        }

        // A cut generator rebuilds its mesh from its own inputs, so once the cutter is gone it would lose the baked
        // holes - every IBakeable generator a cutter cuts has to be baked with it.
        public static List<Component> AffectedGenerators(IEnumerable<TsitskiProBuilderCutter> cutters) {
            HashSet<TsitskiProBuilderCutter> baking = new(cutters.Where(c => c));

            return UnityCompat.FindAll<TsitskiProBuilderCutTarget>()
                .Where(target => target && target.appliedCutters.Any(baking.Contains))
                .SelectMany(target => target.GetComponents<IBakeable>())
                .OfType<Component>()
                .Distinct()
                .ToList();
        }

        private static bool ConfirmBakingGenerators(List<Component> generators) {
            IEnumerable<string> lines = generators.Select(generator =>
                $"- {generator.name} ({ObjectNames.NicifyVariableName(generator.GetType().Name.Replace("TsitskiProBuilder", ""))})");

            return UnityEditor.EditorUtility.DisplayDialog("Bake Cutter",
                "This will bake the following generators:\n\n" + string.Join("\n", lines), "Bake", "Cancel");
        }

        public static void BakeCutters(List<TsitskiProBuilderCutter> cutters) {
            BakeCutters(cutters, AffectedGenerators(cutters));
        }

        public static void BakeCutters(List<TsitskiProBuilderCutter> cutters, List<Component> generators) {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Bake Cutter");
            int group = Undo.GetCurrentGroup();

            HashSet<TsitskiProBuilderCutTarget> bakedTargets = new();
            BakeGenerators(generators, bakedTargets);

            HashSet<TsitskiProBuilderCutter> baking = new(cutters.Where(c => c));
            foreach (TsitskiProBuilderCutTarget target in UnityCompat.FindAll<TsitskiProBuilderCutTarget>()) {
                if (!target || bakedTargets.Contains(target) || !target.appliedCutters.Any(baking.Contains))
                    continue;
                ProBuilderMesh baked = target.Bake();
                if (baked)
                    baked.Optimize();
            }

            foreach (TsitskiProBuilderCutter cutter in baking) {
                if (!cutter)
                    continue;

                MeshFilter faces = cutter.generatedFaces;
                if (faces && faces.sharedMesh && faces.sharedMesh.vertexCount > 0) {
                    Undo.SetTransformParent(faces.transform, cutter.transform.parent, "Bake Cutter");
                    Undo.RecordObject(faces.gameObject, "Bake Cutter");
                    faces.gameObject.name = $"{cutter.name} Faces";
                    foreach (Component part in faces.GetComponents<Component>()) {
                        Undo.RecordObject(part, "Bake Cutter");
                        part.hideFlags = HideFlags.None;
                    }
                }
                else if (faces)
                    Undo.DestroyObjectImmediate(faces.gameObject);

                bool onlyCutter = cutter.GetComponents<Component>().All(c => c is Transform || c == cutter) && cutter.transform.childCount == 0;
                if (onlyCutter)
                    Undo.DestroyObjectImmediate(cutter.gameObject);
                else
                    Undo.DestroyObjectImmediate(cutter);
            }

            Undo.CollapseUndoOperations(group);
        }
    }
}
