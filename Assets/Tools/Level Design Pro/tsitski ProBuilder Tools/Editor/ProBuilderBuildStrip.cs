using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using Tsitski.Core;
using UnityEngine.ProBuilder;
using Object = UnityEngine.Object;

namespace Tsitski.ProBuilderTools {
    public static class ProBuilderBuildStrip {
        private static readonly Dictionary<MeshCollider, Mesh> ColliderMeshes = new();
        private static readonly Dictionary<Type, bool> RequiresProBuilderMesh = new();

        [PostProcessScene(-1)]
        private static void BeforeProBuilder() {
            ColliderMeshes.Clear();

            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            foreach (ProBuilderMesh mesh in UnityCompat.FindAll<ProBuilderMesh>(true)) {
                if (EditorUtility.IsPersistent(mesh))
                    continue;

                MonoBehaviour[] dependents = mesh.GetComponents<MonoBehaviour>().Where(IsDependent).ToArray();

                if (dependents.Length == 0)
                    continue;

                if (mesh.TryGetComponent(out MeshCollider meshCollider))
                    ColliderMeshes[meshCollider] = meshCollider.sharedMesh;

                if (!ProBuilderStripsScripts())
                    continue;

                foreach (MonoBehaviour dependent in dependents)
                    Object.DestroyImmediate(dependent);
            }
        }

        [PostProcessScene(1)]
        private static void AfterProBuilder() {
            foreach (KeyValuePair<MeshCollider, Mesh> pair in ColliderMeshes)
                if (pair.Key && pair.Key.sharedMesh != pair.Value)
                    pair.Key.sharedMesh = pair.Value;

            ColliderMeshes.Clear();
        }

        private static bool IsDependent(MonoBehaviour behaviour) {
            if (!behaviour)
                return false;

            Type type = behaviour.GetType();

            if (type.Namespace == null || !type.Namespace.StartsWith("Tsitski"))
                return false;

            if (!RequiresProBuilderMesh.TryGetValue(type, out bool requires)) {
                requires = type.GetCustomAttributes<RequireComponent>(true).Any(attribute =>
                    attribute.m_Type0 == typeof(ProBuilderMesh) || attribute.m_Type1 == typeof(ProBuilderMesh) ||
                    attribute.m_Type2 == typeof(ProBuilderMesh));
                RequiresProBuilderMesh[type] = requires;
            }

            return requires;
        }

        private static bool ProBuilderStripsScripts() {
            Type processor = typeof(UnityEditor.ProBuilder.ProBuilderEditor).Assembly
                .GetType("UnityEditor.ProBuilder.UnityScenePostProcessor");
            object pref = processor?.GetField("m_ScriptStripping", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
            object value = pref?.GetType().GetProperty("value", BindingFlags.Instance | BindingFlags.Public)?.GetValue(pref);

            return value is not bool strip || strip;
        }
    }
}
