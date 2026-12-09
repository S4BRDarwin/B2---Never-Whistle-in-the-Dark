using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tsitski.Core {
    public sealed class LocalStatsInspector {
        public const string AssetField = "_stats";
        public const string LocalField = "localStats";

        private readonly string _label;
        private Editor _editor;

        public LocalStatsInspector(string label) => _label = label;

        public void Dispose() {
            if (_editor)
                Object.DestroyImmediate(_editor);
            _editor = null;
        }

        public bool Draw(SerializedObject serializedObject, Func<Object, ScriptableObject> localOf, Action<Object> rebuild) {
            serializedObject.Update();
            SerializedProperty asset = serializedObject.FindProperty(AssetField);
            if (asset == null || asset.hasMultipleDifferentValues)
                return false;

            Object target = serializedObject.targetObject;
            bool changed = false;

            if (!asset.objectReferenceValue && !serializedObject.isEditingMultipleObjects) {
                ScriptableObject local = localOf(target);
                if (local) {
                    TsitskiInspector.Headers.Draw($"{_label} Settings");
                    Editor.CreateCachedEditor(local, null, ref _editor);
                    EditorGUI.BeginChangeCheck();
                    TsitskiInspector.hideScriptField = true;
                    try {
                        _editor.OnInspectorGUI();
                    }
                    finally {
                        TsitskiInspector.hideScriptField = false;
                    }
                    if (EditorGUI.EndChangeCheck()) {
                        EditorUtility.SetDirty(target);
                        changed = true;
                    }
                }
            }

            if (serializedObject.isEditingMultipleObjects)
                return changed;

            GUILayout.Space(EditorGUIUtility.singleLineHeight * 0.25f);
            if (!asset.objectReferenceValue) {
                if (GUILayout.Button(new GUIContent($"Save As {_label} Stats…", $"Save these settings as a reusable {_label} Stats asset.")))
                    SaveAs(serializedObject, localOf(target), rebuild);
            }
            else if (GUILayout.Button(new GUIContent($"Copy Stats Into {_label}", "Copy the stats values onto this object and clear the stats.")))
                CopyInto(serializedObject, (ScriptableObject)asset.objectReferenceValue, rebuild);

            return changed;
        }

        private void SaveAs(SerializedObject serializedObject, ScriptableObject local, Action<Object> rebuild) {
            if (!local)
                return;

            string path = StatsSavePanel.Show($"Save {_label} Stats", $"{_label} Stats", $"Save these settings as a reusable {_label} Stats asset.");
            if (string.IsNullOrEmpty(path))
                return;

            ScriptableObject asset = Object.Instantiate(local);
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();

            serializedObject.Update();
            serializedObject.FindProperty(AssetField).objectReferenceValue = asset;
            serializedObject.ApplyModifiedProperties();
            rebuild(serializedObject.targetObject);
            GUIUtility.ExitGUI();
        }

        private static void CopyInto(SerializedObject serializedObject, ScriptableObject asset, Action<Object> rebuild) {
            ScriptableObject copy = LocalStats.Copy(asset);
            serializedObject.Update();
            serializedObject.FindProperty(LocalField).objectReferenceValue = copy;
            serializedObject.FindProperty(AssetField).objectReferenceValue = null;
            serializedObject.ApplyModifiedProperties();
            rebuild(serializedObject.targetObject);
            GUIUtility.ExitGUI();
        }
    }
}
