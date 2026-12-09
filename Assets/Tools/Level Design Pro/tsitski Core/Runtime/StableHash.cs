using UnityEngine;

namespace Tsitski.Core {
    public struct StableHash {
        public const int Version = 1;

        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        private ulong _hash;
        private bool _started;

        private void Mix(ulong value) {
            if (!_started) {
                _hash = Offset;
                _started = true;
            }

            for (int i = 0; i < 8; i++) {
                _hash ^= (value >> (i * 8)) & 0xFF;
                _hash *= Prime;
            }
        }

        public void Add(int value) => Mix((ulong)(uint)value);

        public void Add(bool value) => Mix(value ? 1UL : 2UL);

        public void Add(float value) => Mix((uint)System.BitConverter.SingleToInt32Bits(value));

        public void Add(Vector3 value) {
            Add(value.x);
            Add(value.y);
            Add(value.z);
        }

        public void Add(Quaternion value) {
            Add(value.x);
            Add(value.y);
            Add(value.z);
            Add(value.w);
        }

        public void Add(Matrix4x4 value) {
            for (int i = 0; i < 16; i++)
                Add(value[i]);
        }

        public void Add(string value) {
            Add(value?.Length ?? -1);
            if (value == null)
                return;
            foreach (char c in value)
                Mix(c);
        }

        public int ToHashCode() {
            if (!_started)
                Mix(0);
            int folded = (int)(_hash ^ (_hash >> 32));
            return folded == 0 ? 1 : folded;
        }
    }
}
