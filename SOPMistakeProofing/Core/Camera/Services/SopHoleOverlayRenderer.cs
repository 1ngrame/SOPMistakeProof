using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 在PlayCtrl绘图回调中绘制轻量孔位状态，不复制或重新编码视频帧。
    /// </summary>
    internal static class SopHoleOverlayRenderer
    {
        /// <summary>
        /// 将业务状态转换为现场易区分的灰、黄、绿、红颜色。
        /// </summary>
        internal static Color ResolveStateColor(SopHoleOverlayState state)
        {
            switch (state)
            {
                case SopHoleOverlayState.Current:
                    return Color.Gold;
                case SopHoleOverlayState.Completed:
                    return Color.LimeGreen;
                case SopHoleOverlayState.Abnormal:
                    return Color.OrangeRed;
                default:
                    return Color.Gray;
            }
        }

        /// <summary>
        /// 按原始图到显示窗口的缩放比例绘制孔位轮廓、当前孔号和紧凑颜色图例。
        /// </summary>
        internal static void Draw(
            Graphics graphics,
            IEnumerable<SopHoleOverlayItem> overlayItems,
            float scaleX,
            float scaleY)
        {
            var items = (overlayItems ?? Enumerable.Empty<SopHoleOverlayItem>())
                .Where(item => item != null && item.Polygon != null && item.Polygon.Count >= 3)
                .ToList();
            if (graphics == null || items.Count == 0)
            {
                return;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var labelFont = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold))
            using (var labelTextBrush = new SolidBrush(Color.White))
            using (var labelBackgroundBrush = new SolidBrush(Color.FromArgb(180, 14, 37, 51)))
            {
                foreach (var item in items)
                {
                    var points = item.Polygon
                        .Select(point => new PointF(point.X * scaleX, point.Y * scaleY))
                        .ToArray();
                    var color = ResolveStateColor(item.State);
                    using (var fillBrush = new SolidBrush(Color.FromArgb(55, color)))
                    using (var outlinePen = new Pen(color, item.Highlighted ? 4F : 2F))
                    {
                        graphics.FillPolygon(fillBrush, points);
                        graphics.DrawPolygon(outlinePen, points);
                    }
                    if (item.Highlighted)
                    {
                        using (var highlightPen = new Pen(Color.White, 2F))
                        {
                            graphics.DrawPolygon(highlightPen, points);
                        }
                    }
                    if (item.Highlighted || item.State == SopHoleOverlayState.Current)
                    {
                        var centerX = points.Average(point => point.X);
                        var centerY = points.Average(point => point.Y);
                        var labelSize = graphics.MeasureString(item.HoleId, labelFont);
                        var labelBounds = new RectangleF(
                            centerX - labelSize.Width / 2F - 3F,
                            centerY - labelSize.Height / 2F,
                            labelSize.Width + 6F,
                            labelSize.Height);
                        graphics.FillRectangle(labelBackgroundBrush, labelBounds);
                        graphics.DrawString(item.HoleId, labelFont, labelTextBrush, labelBounds.Left + 3F, labelBounds.Top);
                    }
                }

                const string legend = "灰:待检测  黄:当前  绿:完成  红:异常";
                var legendSize = graphics.MeasureString(legend, labelFont);
                graphics.FillRectangle(labelBackgroundBrush, 6F, 6F, legendSize.Width + 10F, legendSize.Height + 4F);
                graphics.DrawString(legend, labelFont, labelTextBrush, 11F, 8F);
            }
        }
    }
}
