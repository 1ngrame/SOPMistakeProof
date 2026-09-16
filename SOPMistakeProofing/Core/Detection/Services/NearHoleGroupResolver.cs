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
