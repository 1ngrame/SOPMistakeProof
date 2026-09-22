using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 将同一通路内顺序相邻且空间距离过近的孔位视为组合，并按独立停留次数依次分配组合成员。
    /// </summary>
    internal static class NearHoleGroupResolver
    {
        /// <summary>按本工位共同相机视角，将同枪、同通路且顺序连续的近孔生成有序组合快照。</summary>
        internal static IReadOnlyDictionary<string, IReadOnlyList<string>> BuildPlcGroups(
            IReadOnlyList<SopActionItem> actions,
            string slotId,
            IReadOnlyCollection<string> cameraIds,
            int maximumCenterDistancePixels)
        {
            var result = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
            var cameras = new HashSet<string>(
                (cameraIds ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim()),
                StringComparer.OrdinalIgnoreCase);
            if (cameras.Count == 0 || string.IsNullOrWhiteSpace(slotId))
            {
                return result;
            }

            var source = (actions ?? Array.Empty<SopActionItem>())
                .Where(action => action != null && action.Enabled && !string.IsNullOrWhiteSpace(action.HoleId))
                .ToList();
            var safeDistance = Math.Max(1, maximumCenterDistancePixels);
            foreach (var lane in source.GroupBy(action => action.LaneId))
            {
                var ordered = lane.OrderBy(action => action.LaneOrder).ThenBy(action => action.StepNo).ToList();
                var groupStart = 0;
                for (var index = 1; index <= ordered.Count; index++)
                {
                    if (index < ordered.Count
                        && ordered[index - 1].GetGunNumber(slotId) >= 1
                        && ordered[index - 1].GetGunNumber(slotId) <= 3
                        && ordered[index - 1].GetGunNumber(slotId) == ordered[index].GetGunNumber(slotId)
                        && ArePlcHolesClose(ordered[index - 1], ordered[index], cameras, safeDistance))
                    {
                        continue;
                    }

                    if (index - groupStart >= 2)
                    {
                        IReadOnlyList<string> members = ordered.Skip(groupStart).Take(index - groupStart)
                            .Select(action => action.HoleId).ToArray();
                        foreach (var holeId in members)
                        {
                            result[holeId] = members;
                        }
                    }
                    groupStart = index;
                }
            }
            return result;
        }

        /// <summary>同组候选按本组未合格孔顺序分配；未提供质量记录时兼容原期望孔规则，跨组保留歧义。</summary>
        internal static string ResolvePlcHole(
            IReadOnlyList<string> observedHoleIds,
            IReadOnlyDictionary<string, IReadOnlyList<string>> groups,
            IReadOnlyCollection<string> expectedHoleIds,
            IReadOnlyCollection<string> completedHoleIds = null)
        {
            var observed = (observedHoleIds ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var fallback = observed.Length == 1 ? observed[0] : string.Empty;
            if (observed.Length == 0 || groups == null
                || !groups.TryGetValue(observed[0], out var members) || members == null || members.Count < 2)
            {
                return fallback;
            }

            var memberSet = new HashSet<string>(members, StringComparer.OrdinalIgnoreCase);
            if (observed.Any(id => !memberSet.Contains(id)))
            {
                return fallback;
            }
            if (completedHoleIds != null)
            {
                var completed = new HashSet<string>(completedHoleIds, StringComparer.OrdinalIgnoreCase);
                // 组外缺孔不阻塞本组，也不能借用本组证据补齐组外孔；NG不进入已合格集合。
                return members.FirstOrDefault(id => !completed.Contains(id)) ?? fallback;
            }
            var expected = (expectedHoleIds ?? Array.Empty<string>())
                .Where(id => !string.IsNullOrWhiteSpace(id) && memberSet.Contains(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return expected.Length == 1 ? expected[0] : fallback;
        }

        /// <summary>仅比较指定工位的共同有效相机ROI，不使用另一工位观察或主ROI兜底。</summary>
        private static bool ArePlcHolesClose(
            SopActionItem first,
            SopActionItem second,
            ISet<string> cameraIds,
            int maximumCenterDistancePixels)
        {
            var firstCenters = GetConfiguredObservationCenters(first);
            var secondCenters = GetConfiguredObservationCenters(second);
            return firstCenters.Any(pair => cameraIds.Contains(pair.Key)
                && secondCenters.TryGetValue(pair.Key, out var secondCenter)
                && Distance(pair.Value, secondCenter) <= maximumCenterDistancePixels);
        }

        /// <summary>
        /// 根据已完成孔位把当前原始命中分配给近孔组合内第一个待检成员；未启用或不属于组合时保留原孔位。
        /// </summary>
        internal static string ResolveObservedHoleId(
            IReadOnlyList<SopActionItem> actions,
            bool enabled,
            int maximumCenterDistancePixels,
            string observedHoleId,
            ISet<string> completedHoleIds)
        {
            if (!enabled || string.IsNullOrWhiteSpace(observedHoleId))
            {
                return observedHoleId ?? string.Empty;
            }

            var orderedLaneActions = GetOrderedLaneActions(actions, observedHoleId);
            var observedIndex = orderedLaneActions.FindIndex(action =>
                string.Equals(action.HoleId, observedHoleId, StringComparison.OrdinalIgnoreCase));
            if (observedIndex < 0)
            {
                return observedHoleId;
            }

            var safeDistance = Math.Max(1, maximumCenterDistancePixels);
            var groupStart = observedIndex;
            while (groupStart > 0
                   && AreAdjacentHolesClose(orderedLaneActions[groupStart - 1], orderedLaneActions[groupStart], safeDistance))
            {
                groupStart--;
            }

            var groupEnd = observedIndex;
            while (groupEnd + 1 < orderedLaneActions.Count
                   && AreAdjacentHolesClose(orderedLaneActions[groupEnd], orderedLaneActions[groupEnd + 1], safeDistance))
            {
                groupEnd++;
            }
            if (groupStart == groupEnd)
            {
                return observedHoleId;
            }

            var completed = completedHoleIds ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var index = groupStart; index <= groupEnd; index++)
            {
                var candidateHoleId = orderedLaneActions[index].HoleId;
                if (!completed.Contains(candidateHoleId))
                {
                    return candidateHoleId;
                }
            }
            return observedHoleId;
        }

        /// <summary>
        /// 返回原始命中孔位所属通路的有效步骤，并按通路顺序和全局步骤号稳定排序。
        /// </summary>
        private static List<SopActionItem> GetOrderedLaneActions(
            IReadOnlyList<SopActionItem> actions,
            string observedHoleId)
        {
            var source = (actions ?? Array.Empty<SopActionItem>())
                .Where(action => action != null && action.Enabled && !string.IsNullOrWhiteSpace(action.HoleId))
                .ToList();
            var observed = source.FirstOrDefault(action =>
                string.Equals(action.HoleId, observedHoleId, StringComparison.OrdinalIgnoreCase));
            if (observed == null)
            {
                return new List<SopActionItem>();
            }
            return source
                .Where(action => action.LaneId == observed.LaneId)
                .OrderBy(action => action.LaneOrder)
                .ThenBy(action => action.StepNo)
                .ToList();
        }

        /// <summary>
        /// 判断两个顺序相邻孔位是否在任一共同相机视角下足够接近；缺少相机观察时回退兼容主ROI。
        /// </summary>
        private static bool AreAdjacentHolesClose(
            SopActionItem first,
            SopActionItem second,
            int maximumCenterDistancePixels)
        {
            var firstObservations = GetConfiguredObservationCenters(first);
            var secondObservations = GetConfiguredObservationCenters(second);
            foreach (var pair in firstObservations)
            {
                PointF secondCenter;
                if (secondObservations.TryGetValue(pair.Key, out secondCenter)
                    && Distance(pair.Value, secondCenter) <= maximumCenterDistancePixels)
                {
                    return true;
                }
            }

            return firstObservations.Count == 0
                   && secondObservations.Count == 0
                   && first.Roi != null && first.Roi.IsConfigured
                   && second.Roi != null && second.Roi.IsConfigured
                   && Distance(GetCenter(first.Roi), GetCenter(second.Roi)) <= maximumCenterDistancePixels;
        }

        /// <summary>
        /// 提取步骤中全部启用且已配置的相机ROI中心，供跨相机近孔距离判断。
        /// </summary>
        private static Dictionary<string, PointF> GetConfiguredObservationCenters(SopActionItem action)
        {
            return (action.CameraObservations ?? new List<CameraObservationDefinition>())
                .Where(observation => observation != null
                                      && observation.Enabled
                                      && observation.Roi != null
                                      && observation.Roi.IsConfigured
                                      && !string.IsNullOrWhiteSpace(observation.CameraId))
                .GroupBy(observation => observation.CameraId.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    group => group.Key,
                    group => GetCenter(group.First().Roi),
                    StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>计算矩形ROI的中心点。</summary>
        private static PointF GetCenter(HoleRoiDefinition roi)
        {
            return new PointF(roi.X + roi.Width / 2F, roi.Y + roi.Height / 2F);
        }

        /// <summary>计算两个孔位中心之间的欧氏距离。</summary>
        private static double Distance(PointF first, PointF second)
        {
            var deltaX = first.X - second.X;
            var deltaY = first.Y - second.Y;
            return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
        }
    }
}
