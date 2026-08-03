using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 在YV12亮度平面中搜索参考角点，并估计无明显旋转工件的二维平移量。
    /// </summary>
    public sealed class WorkpieceTranslationLocator
    {
        /// <summary>
        /// 使用多个参考角点的中值偏移和残差校验计算当前工件位置。
        /// </summary>
        public WorkpieceLocalizationResult Locate(
            DecodedVideoFrameEventArgs frame,
            WorkpieceLocalizationDefinition configuration)
        {
            var result = new WorkpieceLocalizationResult
            {
                Timestamp = frame == null ? DateTime.UtcNow : frame.Timestamp
            };

            if (configuration == null || !configuration.Enabled)
            {
                result.IsValid = true;
                result.Confidence = 1D;
                result.Reason = "动态定位未启用，使用标准ROI。";
                return result;
            }

            if (frame == null || frame.Yv12Data == null || frame.Width < 8 || frame.Height < 8)
            {
                result.Reason = "没有可用于定位的解码帧。";
                return result;
            }

            var referenceCorners = (configuration.ReferenceCorners ?? new List<ImagePointDefinition>())
                .Where(point => point != null)
                .ToList();
            var minimumCorners = Math.Max(2, configuration.MinimumValidCorners);
            if (referenceCorners.Count < minimumCorners)
            {
                result.Reason = string.Format("参考角点不足，至少需要{0}个。", minimumCorners);
                return result;
            }

            var candidates = new List<CornerMatch>();
            foreach (var reference in referenceCorners)
            {
                var match = FindBestCorner(frame, reference, configuration.SearchRadiusPixels);
                if (match.Score >= configuration.MinimumCornerScore)
                {
                    candidates.Add(match);
                }
            }

            if (candidates.Count < minimumCorners)
            {
                result.ValidCornerCount = candidates.Count;
                result.Reason = "角点响应不足，画面可能被遮挡或工件超出搜索范围。";
                return result;
            }

            var medianX = Median(candidates.Select(item => item.OffsetX));
            var medianY = Median(candidates.Select(item => item.OffsetY));
            var maximumResidual = Math.Max(2D, configuration.MaximumCornerResidualPixels);
            var inliers = candidates.Where(item => Distance(item.OffsetX, item.OffsetY, medianX, medianY) <= maximumResidual).ToList();
            if (inliers.Count < minimumCorners)
            {
                result.ValidCornerCount = inliers.Count;
                result.Reason = "角点偏移不一致，拒绝可能由桁架或人员边缘造成的错误定位。";
                return result;
            }

            result.IsValid = true;
            result.OffsetX = (float)inliers.Average(item => item.OffsetX);
            result.OffsetY = (float)inliers.Average(item => item.OffsetY);
            result.ValidCornerCount = inliers.Count;
            var averageScore = inliers.Average(item => item.Score);
            result.Confidence = Math.Min(1D, averageScore / Math.Max(1D, configuration.MinimumCornerScore * 3D))
                                * inliers.Count / referenceCorners.Count;
            result.Reason = string.Format("{0}个角点定位有效，偏移({1:0.0}, {2:0.0})px。", inliers.Count, result.OffsetX, result.OffsetY);
            return result;
        }

        /// <summary>
        /// 在参考角点周围先粗搜再精搜二维梯度响应最高的位置。
        /// </summary>
        private static CornerMatch FindBestCorner(
            DecodedVideoFrameEventArgs frame,
            ImagePointDefinition reference,
            int configuredRadius)
        {
            var radius = Math.Max(4, configuredRadius);
            var minimumX = Math.Max(3, reference.X - radius);
            var maximumX = Math.Min(frame.Width - 4, reference.X + radius);
            var minimumY = Math.Max(3, reference.Y - radius);
            var maximumY = Math.Min(frame.Height - 4, reference.Y + radius);
            var bestX = reference.X;
            var bestY = reference.Y;
            var bestScore = 0D;

            for (var y = minimumY; y <= maximumY; y += 2)
            {
                for (var x = minimumX; x <= maximumX; x += 2)
                {
                    var score = CalculateCornerScore(frame.Yv12Data, frame.Width, frame.Height, x, y, 2);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestX = x;
                        bestY = y;
                    }
                }
            }

            for (var y = Math.Max(3, bestY - 3); y <= Math.Min(frame.Height - 4, bestY + 3); y++)
            {
                for (var x = Math.Max(3, bestX - 3); x <= Math.Min(frame.Width - 4, bestX + 3); x++)
                {
                    var score = CalculateCornerScore(frame.Yv12Data, frame.Width, frame.Height, x, y, 2);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestX = x;
                        bestY = y;
                    }
                }
            }

            return new CornerMatch
            {
                OffsetX = bestX - reference.X,
                OffsetY = bestY - reference.Y,
                Score = bestScore
            };
        }

        /// <summary>
        /// 计算局部窗口在水平和垂直方向同时具备强梯度时的角点响应。
        /// </summary>
        private static double CalculateCornerScore(byte[] luminance, int width, int height, int centerX, int centerY, int radius)
        {
            double sumHorizontal = 0D;
            double sumVertical = 0D;
            var samples = 0;
            for (var y = Math.Max(1, centerY - radius); y <= Math.Min(height - 2, centerY + radius); y++)
            {
                for (var x = Math.Max(1, centerX - radius); x <= Math.Min(width - 2, centerX + radius); x++)
                {
                    var horizontal = luminance[y * width + x + 1] - luminance[y * width + x - 1];
                    var vertical = luminance[(y + 1) * width + x] - luminance[(y - 1) * width + x];
                    sumHorizontal += horizontal * horizontal;
                    sumVertical += vertical * vertical;
                    samples++;
                }
            }

            return samples == 0 ? 0D : Math.Min(sumHorizontal, sumVertical) / samples;
        }

        /// <summary>
        /// 计算一组偏移量的中值以抑制单个错误角点。
        /// </summary>
        private static double Median(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(item => item).ToList();
            if (sorted.Count == 0)
            {
                return 0D;
            }

            var middle = sorted.Count / 2;
            return sorted.Count % 2 == 0 ? (sorted[middle - 1] + sorted[middle]) / 2D : sorted[middle];
        }

        /// <summary>
        /// 计算两个二维偏移向量之间的欧氏距离。
        /// </summary>
        private static double Distance(double x1, double y1, double x2, double y2)
        {
            var dx = x1 - x2;
            var dy = y1 - y2;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        private sealed class CornerMatch
        {
            public double OffsetX { get; set; }

            public double OffsetY { get; set; }

            public double Score { get; set; }
        }
    }
}
