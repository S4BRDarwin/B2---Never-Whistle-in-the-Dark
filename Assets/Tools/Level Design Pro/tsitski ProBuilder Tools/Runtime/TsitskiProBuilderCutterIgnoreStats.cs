using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tsitski.ProBuilderTools {
    [CreateAssetMenu(menuName = "tsitski ProBuilder Tools/Cutter Ignore Stats", fileName = "Cutter Ignore Stats")]
    public class TsitskiProBuilderCutterIgnoreStats : ScriptableObject {
        [Tooltip(Tooltips.IgnoreParent)] public bool ignoreParent;
        [Tooltip(Tooltips.IgnoreChildren)] public bool ignoreChildren;
        [Tooltip(Tooltips.IgnorePrefabMeshes)] public bool ignorePrefabMeshes;
        [Tooltip(Tooltips.IgnoreLayers)] public LayerMask ignoreLayers;
        [Tooltip(Tooltips.IgnoreTags)] public List<string> ignoreTags = new();

        public static event Action<TsitskiProBuilderCutterIgnoreStats> Changed;

        public void NotifyChanged() => Changed?.Invoke(this);

        private void OnValidate() => Changed?.Invoke(this);
    }
}
