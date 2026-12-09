using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tsitski.Core {
    public static class LocalStats {
        private static readonly Dictionary<ScriptableObject, Object> Owners = new();

        public static T Get<T>(Object owner, ref T local, Action<T> defaults = null) where T : ScriptableObject {
            if (!local) {
                local = ScriptableObject.CreateInstance<T>();
                local.name = $"Local {typeof(T).Name}";
                FillEmptyCollections(local);
                defaults?.Invoke(local);
                Claim(owner, local);
                return local;
            }

            if (Owners.TryGetValue(local, out Object current) && current && current != owner) {
                local = Object.Instantiate(local);
                local.name = $"Local {typeof(T).Name}";
                Claim(owner, local);
                return local;
            }

            Owners[local] = owner;
            return local;
        }

        public static T Copy<T>(T source) where T : ScriptableObject {
            T copy = Object.Instantiate(source);
            copy.name = $"Local {typeof(T).Name}";
            return copy;
        }

        private static void FillEmptyCollections(object target) {
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                                                         System.Reflection.BindingFlags.NonPublic;
            for (Type type = target.GetType(); type != null && type != typeof(ScriptableObject); type = type.BaseType)
                foreach (System.Reflection.FieldInfo field in type.GetFields(flags | System.Reflection.BindingFlags.DeclaredOnly)) {
                    if (field.GetValue(target) != null || field.IsNotSerialized)
                        continue;
                    if (field.FieldType.IsArray)
                        field.SetValue(target, Array.CreateInstance(field.FieldType.GetElementType()!, 0));
                    else if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(List<>))
                        field.SetValue(target, Activator.CreateInstance(field.FieldType));
                }
        }

        private static void Claim(Object owner, ScriptableObject local) {
            Owners[local] = owner;
#if UNITY_EDITOR
            if (owner && !Application.isPlaying)
                EditorUtility.SetDirty(owner);
#endif
        }
    }
}
