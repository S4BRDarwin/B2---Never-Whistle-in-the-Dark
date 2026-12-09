using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Tsitski.Core {
    public abstract class TsitskiSettingsSection {
        public abstract string header { get; }
        public virtual int order => 100;
        public abstract string[] properties { get; }

        private static List<TsitskiSettingsSection> _all;

        public static List<TsitskiSettingsSection> All => _all ??= TypeCache.GetTypesDerivedFrom<TsitskiSettingsSection>()
            .Where(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
            .Select(type => (TsitskiSettingsSection)Activator.CreateInstance(type))
            .OrderBy(section => section.order)
            .ThenBy(section => section.header)
            .ToList();
    }

    internal class CoreSettingsSection : TsitskiSettingsSection {
        public override string header => "Core";
        public override int order => 0;

        public override string[] properties => new[] {
            nameof(TsitskiSettings.defaultMeshMaterial),
            nameof(TsitskiSettings.rebuildAfterDragging),
            nameof(TsitskiSettings.autoNameGenerators),
            nameof(TsitskiSettings.gizmosOnlyOnSelected),
            nameof(TsitskiSettings.markContributeGI),
            nameof(TsitskiSettings.markOcclusionStatic),
            nameof(TsitskiSettings.placementLayers),
            nameof(TsitskiSettings.stepPhysicsSteps),
            nameof(TsitskiSettings.showReviewButton),
        };
    }
}
