using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>同一帧的孔位候选及跨枪歧义；调用方必须同时传递歧义枪号，不能只按枪过滤孔号后直接绑定。</summary>
    public sealed class GunHoleCandidateResolution
    {
        public IReadOnlyList<string> HoleIds { get; init; } = Array.Empty<string>();
        public IReadOnlyList<int> AmbiguousGunNumbers { get; init; } = Array.Empty<int>();
    }

    /// <summary>为在线显示和PLC动作绑定提供相同的空间候选规则，不依赖SOP期待孔位。</summary>
    public static class GunHoleCandidateResolver
    {
        // 重叠ROI只有最近中心同时具备绝对和相对优势才消歧，避免相邻孔中心微小差异造成误绑定。
        private const double MinimumCenterDistanceAdvantage = 8D;
        private const double MaximumNearestDistanceRatio = 0.65D;

        /// <summary>分别解析每个枪嘴后合并候选；保留同枪多孔和跨枪歧义，不将整帧强行缩减为一个孔。</summary>
        public static GunHoleCandidateResolution Resolve(
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons,
            IReadOnlyDictionary<string, int> holeGunNumbers,
            IReadOnlyList<PointF> tips)
        {
            var holes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ambiguousGuns = new HashSet<int>();
            if (tips != null)
            {
                foreach (var tip in tips)
                {
                    var candidate = ResolveTip(polygons, holeGunNumbers, tip);
                    holes.UnionWith(candidate.HoleIds);
                    ambiguousGuns.UnionWith(candidate.AmbiguousGunNumbers);
                }
            }
            return new GunHoleCandidateResolution
            {
                HoleIds = holes.OrderBy(hole => hole, StringComparer.OrdinalIgnoreCase).ToArray(),
                AmbiguousGunNumbers = ambiguousGuns.OrderBy(gun => gun).ToArray()
            };
        }

        /// <summary>仅从真实命中且已分枪的ROI解析单点；无法可靠消歧时保留全部候选，并标记跨枪重叠。</summary>
        public static GunHoleCandidateResolution ResolveTip(
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons,
            IReadOnlyDictionary<string, int> holeGunNumbers,
            PointF tip)
        {
            if (polygons == null || holeGunNumbers == null || !float.IsFinite(tip.X) || !float.IsFinite(tip.Y))
            {
                return new GunHoleCandidateResolution();
            }
            var candidates = new List<(string HoleId, int GunNumber, double Distance)>();
            foreach (var entry in polygons)
            {
                if (!holeGunNumbers.TryGetValue(entry.Key, out var gun) || gun < 1 || gun > 3
                    || entry.Value == null || entry.Value.Count < 3
                    || entry.Value.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y))
                    || !ReferenceToLiveCoordinateMapper.Contains(entry.Value, tip))
                {
                    continue;
                }
                var centerX = entry.Value.Average(point => (double)point.X);
                var centerY = entry.Value.Average(point => (double)point.Y);
                var distance = Math.Sqrt(Math.Pow(tip.X - centerX, 2D) + Math.Pow(tip.Y - centerY, 2D));
                candidates.Add((entry.Key, gun, distance));
            }
            candidates.Sort((left, right) => left.Distance.CompareTo(right.Distance));
            if (candidates.Count > 1
                && candidates[1].Distance - candidates[0].Distance >= MinimumCenterDistanceAdvantage
                && candidates[0].Distance <= candidates[1].Distance * MaximumNearestDistanceRatio)
            {
                candidates.RemoveRange(1, candidates.Count - 1);
            }
            var guns = candidates.Select(candidate => candidate.GunNumber).Distinct().OrderBy(gun => gun).ToArray();
            return new GunHoleCandidateResolution
            {
                HoleIds = candidates.Select(candidate => candidate.HoleId)
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(hole => hole, StringComparer.OrdinalIgnoreCase).ToArray(),
                AmbiguousGunNumbers = guns.Length > 1 ? guns : Array.Empty<int>()
            };
        }
    }
}
