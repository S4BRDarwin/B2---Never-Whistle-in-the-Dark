using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tsitski.Core {
    public interface IPivotShiftable {
        bool CanShiftPivot(out string reason);
        void ShiftLocalPoints(Vector3 offset);
        void ApplyPivotShift();

        bool CanRotatePivot(Quaternion rotation, out string reason) {
            reason = "it can't keep its shape when its pivot rotates.";
            return false;
        }

        void RotateLocalPoints(Quaternion rotation) { }
    }

    public static class PivotShift {
        private const float YawTolerance = 0.01f;

        public static List<Vector3> Shifted(List<Vector3> points, Vector3 offset) => points?.Select(p => p + offset).ToList();

        public static List<Vector3> Rotated(List<Vector3> points, Quaternion rotation) => points?.Select(p => rotation * p).ToList();

        public static bool IsYaw(Quaternion rotation) => Vector3.Angle(rotation * Vector3.up, Vector3.up) < YawTolerance;

        public static bool CanRotate(IPivotShiftable shiftable, Quaternion rotation, bool upright, out string reason) {
            if (!shiftable.CanShiftPivot(out reason))
                return false;

            if (upright && !IsYaw(rotation)) {
                reason = "it builds up along its local Y axis, so only a rotation around Y can be reset.";
                return false;
            }

            reason = null;
            return true;
        }
    }
}
