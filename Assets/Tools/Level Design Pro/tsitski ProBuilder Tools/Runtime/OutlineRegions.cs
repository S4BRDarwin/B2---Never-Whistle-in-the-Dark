using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tsitski.ProBuilderTools {
    public static class OutlineRegions {
        public static List<(List<Vector2> outline, List<List<Vector2>> holes)> Union(IEnumerable<List<Vector2>> shapes) =>
            Convert(PolygonBoolean.Union(shapes.Select(ToD2)));

        public static List<(List<Vector2> outline, List<List<Vector2>> holes)> Subtract(List<Vector2> outline, IEnumerable<List<Vector2>> cutters) =>
            Convert(PolygonBoolean.Subtract(ToD2(outline), cutters.Select(ToD2)));

        private static List<D2> ToD2(List<Vector2> loop) => loop.Select(D2.From).ToList();

        private static List<Vector2> ToVector2(List<D2> loop) => loop.Select(p => p.ToVector2()).ToList();

        private static List<(List<Vector2>, List<List<Vector2>>)> Convert(List<(List<D2> outline, List<List<D2>> holes)> regions) =>
            regions.Select(r => (ToVector2(r.outline), r.holes.Select(ToVector2).ToList())).ToList();
    }
}
