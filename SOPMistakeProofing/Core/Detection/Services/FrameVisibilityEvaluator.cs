using System;
using System.Drawing;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 通过ROI亮度、对比度和过曝欠曝比例判断当前画面能否提供有效视觉证据。
    /// </summary>
    public sealed class FrameVisibilityEvaluator
    {
        /// <summary>
        /// 检查指定动态ROI是否位于图像内且没有大面积失去纹理或曝光范围。
        /// </summary>
        public FrameVisibilityResult Evaluate(DecodedVideoFrameEventArgs frame, RectangleF roi)
        {
            var result = new FrameVisibilityResult();
            if (frame == null || frame.Yv12Data == null || frame.Width <= 0 || frame.Height <= 0)
            {
                result.Reason = "没有可用图像。";
                return result;
            }

            var area = Rectangle.Intersect(
                Rectangle.Round(roi),
                new Rectangle(0, 0, frame.Width, frame.Height));
            if (area.Width < 4 || area.Height < 4 || area.Width * area.Height < roi.Width * roi.Height * 0.8F)
            {
                result.Reason = "动态ROI超出当前画面。";
                return result;
            }

            double sum = 0D;
            double sumSquared = 0D;
            var clipped = 0;
            var sampled = 0;
            var step = Math.Max(1, Math.Min(area.Width, area.Height) / 80);
            for (var y = area.Top; y < area.Bottom; y += step)
            {
                for (var x = area.Left; x < area.Right; x += step)
                {
                    var value = frame.Yv12Data[y * frame.Width + x];
                    sum += value;
                    sumSquared += value * value;
                    if (value <= 8 || value >= 247)
                    {
                        clipped++;
                    }
                    sampled++;
                }
            }

            result.MeanBrightness = sampled == 0 ? 0D : sum / sampled;
            var variance = sampled == 0 ? 0D : sumSquared / sampled - result.MeanBrightness * result.MeanBrightness;
            result.StandardDeviation = Math.Sqrt(Math.Max(0D, variance));
            result.ClippedPixelRatio = sampled == 0 ? 1D : (double)clipped / sampled;
            result.IsValid = result.MeanBrightness >= 12D
                             && result.MeanBrightness <= 243D
                             && result.StandardDeviation >= 7D
                             && result.ClippedPixelRatio <= 0.75D;
            result.Reason = result.IsValid
                ? "当前孔位画面有效。"
                : "当前孔位缺少纹理或曝光异常，按遮挡/无效证据处理。";
            return result;
        }
    }
}
