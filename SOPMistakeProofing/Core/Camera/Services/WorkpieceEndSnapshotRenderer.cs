using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 将工件结束原图与最终孔位状态合成为可追溯的PNG效果图。
    /// </summary>
    internal static class WorkpieceEndSnapshotRenderer
    {
        /// <summary>
        /// 保持原图像素尺寸，在图外添加可换行的说明条，并按传入状态绘制全部孔号；不修改原位图。
        /// </summary>
        internal static void Save(
            Bitmap frame,
            IEnumerable<SopHoleOverlayItem> overlays,
            Size sourceSize,
            string title,
            string details,
            string outputPath)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }
            if (sourceSize.Width <= 0 || sourceSize.Height <= 0)
            {
                throw new ArgumentException("孔位坐标源尺寸必须大于零。", nameof(sourceSize));
            }
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                throw new ArgumentException("结束效果图保存路径不能为空。", nameof(outputPath));
            }

            var items = (overlays ?? Enumerable.Empty<SopHoleOverlayItem>())
                .Where(item => item != null && item.Polygon != null && item.Polygon.Count >= 3)
                .Select(item => item.Clone())
                .ToList();
            // 结束图保留传入的最终状态，取消实时当前孔高亮，统一补绘全部孔号。
            foreach (var item in items)
            {
                item.Highlighted = false;
            }

            var margin = Math.Max(4F, Math.Min(20F, frame.Width / 40F));
            var textWidth = Math.Max(1F, frame.Width - margin * 2F);
            using (var titleFont = new Font("Microsoft YaHei UI", 20F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var detailsFont = new Font("Microsoft YaHei UI", 15F, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var labelFont = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var textBrush = new SolidBrush(Color.White))
            using (var backgroundBrush = new SolidBrush(Color.FromArgb(210, 14, 37, 51)))
            using (var format = new StringFormat { Trimming = StringTrimming.None })
            using (var measurementImage = new Bitmap(1, 1))
            using (var measurement = Graphics.FromImage(measurementImage))
            {
                title = title ?? string.Empty;
                details = details ?? string.Empty;
                var titleHeight = (float)Math.Ceiling(measurement.MeasureString(title, titleFont, (int)textWidth, format).Height);
                var detailsHeight = string.IsNullOrEmpty(details)
                    ? 0F
                    : (float)Math.Ceiling(measurement.MeasureString(details, detailsFont, (int)textWidth, format).Height);
                var headerHeight = (int)Math.Ceiling(margin * 3F + titleHeight + detailsHeight);
                using (var output = new Bitmap(frame.Width, checked(frame.Height + headerHeight), PixelFormat.Format24bppRgb))
                using (var graphics = Graphics.FromImage(output))
                {
                    graphics.Clear(Color.FromArgb(14, 37, 51));
                    graphics.DrawString(title, titleFont, textBrush,
                        new RectangleF(margin, margin, textWidth, titleHeight + 1F), format);
                    graphics.DrawString(details, detailsFont, textBrush,
                        new RectangleF(margin, margin * 2F + titleHeight, textWidth, detailsHeight + 1F), format);
                    graphics.DrawImageUnscaled(frame, 0, headerHeight);
                    graphics.TranslateTransform(0F, headerHeight);
                    graphics.SetClip(new Rectangle(0, 0, frame.Width, frame.Height));
                    var scaleX = frame.Width / (float)sourceSize.Width;
                    var scaleY = frame.Height / (float)sourceSize.Height;
                    SopHoleOverlayRenderer.Draw(graphics, items, scaleX, scaleY);
                    foreach (var item in items)
                    {
                        var label = item.HoleId ?? string.Empty;
                        var labelSize = graphics.MeasureString(label, labelFont);
                        var centerX = item.Polygon.Average(point => point.X) * scaleX;
                        var centerY = item.Polygon.Average(point => point.Y) * scaleY;
                        var x = Math.Max(0F, Math.Min(frame.Width - labelSize.Width - 6F, centerX - labelSize.Width / 2F - 3F));
                        var y = Math.Max(0F, Math.Min(frame.Height - labelSize.Height, centerY - labelSize.Height / 2F));
                        graphics.FillRectangle(backgroundBrush, x, y, labelSize.Width + 6F, labelSize.Height);
                        using (var stateBrush = new SolidBrush(SopHoleOverlayRenderer.ResolveStateColor(item.State)))
                        {
                            graphics.DrawString(label, labelFont, stateBrush, x + 3F, y);
                        }
                    }
                    graphics.ResetTransform();
                    graphics.ResetClip();
                    output.Save(outputPath, ImageFormat.Png);
                }
            }
        }
    }
}