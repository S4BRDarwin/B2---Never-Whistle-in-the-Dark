using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Tsitski.ProBuilderTools {
    [InitializeOnLoad]
    internal class TextMeshPro3FontRepair : AssetPostprocessor {
        private const string DemoFolder = "tsitski ProBuilder Tools/Demo/";

        static TextMeshPro3FontRepair() => EditorApplication.delayCall += Repair;

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) {
            if (imported.Any(path => path.Contains(DemoFolder)))
                EditorApplication.delayCall += Repair;
        }

        private static void Repair() {
            bool repaired = false;

            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset")) {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.Contains(DemoFolder))
                    continue;

                TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (!font || font.material && font.hashCode != 0 && font.materialHashCode != 0)
                    continue;

                if (!font.material)
                    font.material = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>().FirstOrDefault();
                if (!font.material)
                    continue;

                font.hashCode = TMP_TextUtilities.GetSimpleHashCode(font.name);
                font.materialHashCode = TMP_TextUtilities.GetSimpleHashCode(font.material.name);
                EditorUtility.SetDirty(font);
                repaired = true;
            }

            if (!repaired)
                return;

            AssetDatabase.SaveAssets();
            foreach (TMP_Text text in Object.FindObjectsOfType<TMP_Text>())
                text.SetAllDirty();
        }
    }
}
