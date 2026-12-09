using System;
using UnityEditor;
using UnityEngine;

namespace Tsitski.Core {
    public class TsitskiSettingsWindow : EditorWindow {
        public static event Action NamingAllGenerators;
        public static event Action SettingsChanged;

        private const float Margin = 10f;
        private const float SectionSpacing = 8f;
        private const float AccentHeight = 2f;
        private static readonly Color Accent = HandleTheme.Path;
        private static readonly Color BannerColor = new(0f, 0f, 0f, 0.18f);

        private UnityEditor.Editor _editor;
        private Vector2 _scroll;

        private static GUIStyle _title;
        private static GUIStyle _sectionHeader;
        private static GUIStyle _section;
        private static GUIStyle _footer;

        private static GUIStyle Title => _title ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 15 };
        private static GUIStyle SectionHeader => _sectionHeader ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        private static GUIStyle Section => _section ??= new GUIStyle(EditorStyles.helpBox) { padding = new RectOffset(10, 10, 6, 8) };
        private static GUIStyle Footer => _footer ??= new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft };

        [MenuItem("Tools/tsitski/Settings", false, 10000)]
        private static void Open() {
            TsitskiSettingsWindow window = GetWindow<TsitskiSettingsWindow>(true, "tsitski Settings");
            window.minSize = new Vector2(380f, 260f);
            window.Show();
        }

        private void OnDisable() {
            if (_editor)
                DestroyImmediate(_editor);
        }

        private void OnGUI() {
            TsitskiSettings settings = TsitskiSettings.Instance;
            if (!settings)
                return;

            UnityEditor.Editor.CreateCachedEditor(settings, null, ref _editor);
            SerializedObject serializedObject = _editor.serializedObject;
            serializedObject.Update();

            DrawBanner();

            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp(position.width * 0.45f, 150f, 260f);

            using (EditorGUILayout.ScrollViewScope scroll = new(_scroll)) {
                _scroll = scroll.scrollPosition;
                GUILayout.Space(SectionSpacing);

                foreach (TsitskiSettingsSection section in TsitskiSettingsSection.All) {
                    if (section.properties.Length > 0)
                        DrawSection(section, serializedObject);
                }
            }

            EditorGUIUtility.labelWidth = labelWidth;
            DrawFooter(settings);

            bool wasAutoNaming = settings.autoNameGenerators;
            if (!serializedObject.ApplyModifiedProperties())
                return;

            AssetDatabase.SaveAssetIfDirty(settings);
            if (!wasAutoNaming && settings.autoNameGenerators)
                NameAllGenerators();
            SettingsChanged?.Invoke();
        }

        private static void DrawBanner() {
            Rect banner = EditorGUILayout.BeginVertical();
            EditorGUI.DrawRect(banner, BannerColor);
            GUILayout.Space(Margin);
            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Space(Margin);
                GUILayout.Label("tsitski Settings", Title);
                GUILayout.Space(Margin);
            }
            GUILayout.Space(Margin);
            EditorGUILayout.EndVertical();

            Rect line = GUILayoutUtility.GetRect(1f, AccentHeight, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(line, Accent);
        }

        private static void DrawSection(TsitskiSettingsSection section, SerializedObject serializedObject) {
            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Space(Margin);
                using (new EditorGUILayout.VerticalScope(Section)) {
                    GUILayout.Label(section.header, SectionHeader);
                    Rect underline = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
                    EditorGUI.DrawRect(underline, new Color(Accent.r, Accent.g, Accent.b, 0.6f));
                    GUILayout.Space(4f);

                    foreach (string propertyName in section.properties) {
                        SerializedProperty property = serializedObject.FindProperty(propertyName);
                        if (property != null)
                            EditorGUILayout.PropertyField(property, true);
                    }
                }
                GUILayout.Space(Margin);
            }

            GUILayout.Space(SectionSpacing);
        }

        private static void DrawFooter(TsitskiSettings settings) {
            Rect line = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(line, BannerColor);

            using (new EditorGUILayout.HorizontalScope()) {
                GUILayout.Space(Margin);
                GUILayout.Label(AssetDatabase.GetAssetPath(settings), Footer, GUILayout.MinWidth(0f));
                if (GUILayout.Button(new GUIContent("Select Asset", "Select the settings asset in the Project window."), EditorStyles.miniButton, GUILayout.Width(80f))) {
                    Selection.activeObject = settings;
                    EditorGUIUtility.PingObject(settings);
                }
                GUILayout.Space(Margin);
            }

            GUILayout.Space(4f);
        }

        public static void NameAllGenerators() {
            foreach (TsitskiArray array in UnityCompat.FindAll<TsitskiArray>())
                if (((IGenerated)array).generator == null)
                    TsitskiSettings.AutoName(array, array.stats, "Array");
            NamingAllGenerators?.Invoke();
        }
    }
}
