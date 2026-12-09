using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Tsitski.Core {
    public static class SceneRectSelection {
        private const float DragThreshold = 4f;

        private static bool _dragging;

        public static bool additive { get; private set; }

        public static void ClearIfReplacing(IEnumerable<PathPointHandles> handles) {
            if (additive)
                return;

            foreach (PathPointHandles handle in handles)
                handle?.selected.Clear();
        }

        public static bool Handle(int hash, ref Vector2 start, ref Vector2 end, out Rect rect) {
            rect = default;
            Event e = Event.current;
            int id = GUIUtility.GetControlID(hash, FocusType.Passive);

            switch (e.GetTypeForControl(id)) {
                case EventType.Layout:
                    if (!e.alt)
                        HandleUtility.AddDefaultControl(id);
                    break;
                case EventType.MouseDown:
                    if (e.button == 0 && !e.alt && HandleUtility.nearestControl == id) {
                        if (e.shift && ToggleOtherObject(e.mousePosition)) {
                            e.Use();
                            break;
                        }

                        GUIUtility.hotControl = id;
                        start = end = e.mousePosition;
                        _dragging = false;
                        additive = e.shift || EditorGUI.actionKey;
                        e.Use();
                    }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) {
                        end = e.mousePosition;
                        _dragging |= Vector2.Distance(start, end) > DragThreshold;
                        HandleUtility.Repaint();
                        e.Use();
                    }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) {
                        GUIUtility.hotControl = 0;
                        e.Use();

                        if (!_dragging) {
                            if (!additive)
                                Selection.activeGameObject = HandleUtility.PickGameObject(e.mousePosition, false);
                            return false;
                        }

                        _dragging = false;
                        rect = MinMax(start, end);
                        return true;
                    }
                    break;
                case EventType.Repaint:
                    if (GUIUtility.hotControl == id && _dragging) {
                        Handles.BeginGUI();
                        EditorStyles.selectionRect.Draw(MinMax(start, end), GUIContent.none, false, false, false, false);
                        Handles.EndGUI();
                    }
                    break;
            }

            return false;
        }

        private static bool ToggleOtherObject(Vector2 mousePosition) {
            GameObject picked = HandleUtility.PickGameObject(mousePosition, false);
            Transform owner = Selection.activeTransform;
            if (!picked || owner && picked.transform.IsChildOf(owner))
                return false;

            List<Object> selection = new(Selection.objects);
            if (!selection.Remove(picked))
                selection.Add(picked);
            Selection.objects = selection.ToArray();
            return true;
        }

        private static Rect MinMax(Vector2 a, Vector2 b) => Rect.MinMaxRect(
            Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
}
