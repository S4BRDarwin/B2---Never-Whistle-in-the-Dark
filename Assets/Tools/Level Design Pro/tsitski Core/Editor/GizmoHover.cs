using UnityEditor;
using UnityEngine;

namespace Tsitski.Core {
    [InitializeOnLoad]
    public static class GizmoHover {
        private static bool _hovering;
        private static Vector2 _point;
        private static bool _hiding;
        private static bool _toolHidden;

        static GizmoHover() {
            SceneView.beforeSceneGui += _ => _hovering = false;
            SceneView.duringSceneGui += HideUnityTool;
        }

        public static void Track(Vector3 position, float pickSize) {
            if (GUIUtility.hotControl != 0 || HandleUtility.DistanceToCircle(position, pickSize) > 0f)
                return;
            _hovering = true;
            _point = HandleUtility.WorldToGUIPoint(position);
        }

        public static bool Hides(Vector3 pivot) {
            if (GUIUtility.hotControl != 0)
                return _hiding;
            bool hides = Covers(pivot);
            if (hides != _hiding) {
                _hiding = hides;
                HandleUtility.Repaint();
            }

            return hides;
        }

        private static void HideUnityTool(SceneView view) {
            if (GUIUtility.hotControl != 0) {
                if (_toolHidden)
                    Tools.hidden = true;
                return;
            }

            if (_toolHidden && !Tools.hidden)
                _toolHidden = false;

            bool covers = Covers(Tools.handlePosition);
            if (covers && !Tools.hidden) {
                Tools.hidden = true;
                _toolHidden = true;
                view.Repaint();
            }
            else if (!covers && _toolHidden) {
                Tools.hidden = false;
                _toolHidden = false;
                view.Repaint();
            }
        }

        private static bool Covers(Vector3 pivot) {
            if (!_hovering || GUIUtility.hotControl != 0 || !Camera.current)
                return false;
            Vector2 centre = HandleUtility.WorldToGUIPoint(pivot);
            Vector3 side = Handles.inverseMatrix.MultiplyVector(Camera.current.transform.right).normalized;
            float radius = (HandleUtility.WorldToGUIPoint(pivot + side * HandleUtility.GetHandleSize(pivot)) - centre).magnitude * 1.15f;
            return (_point - centre).magnitude <= radius;
        }
    }
}
