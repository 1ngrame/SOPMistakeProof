using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using SkiaSharp;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;
using YoloDotNet;
using YoloDotNet.Enums;
using YoloDotNet.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用YoloDotNet和CUDA从海康YV12抽样帧中检测person类别。
    /// </summary>
    public sealed class YoloDotNetPersonDetector : IDisposable
    {
        private const int InputSize = 640;
        private readonly Yolo _yolo;
        private readonly double _confidenceThreshold;
        private readonly double _iouThreshold;
        private bool _disposed;

        /// <summary>
        /// 按参考Demo参数创建YoloDotNet会话并预热指定GPU。
        /// </summary>
        public YoloDotNetPersonDetector(
            string modelPath,
            bool useCuda = true,
            int gpuId = 0,
            double confidenceThreshold = 0.25,
            double iouThreshold = 0.45)
        {
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
            {
                throw new FileNotFoundException("未找到YOLOv8 ONNX模型。", modelPath);
            }

            _confidenceThreshold = confidenceThreshold;
            _iouThreshold = iouThreshold;
            _yolo = new Yolo(new YoloOptions
            {
                OnnxModel = Path.GetFullPath(modelPath),
                ModelType = ModelType.ObjectDetection,
                Cuda = useCuda,
                GpuId = gpuId,
                PrimeGpu = useCuda,
                ImageResize = ImageResize.Proportional
            });
            ExecutionProvider = useCuda ? "CUDA" : "CPU";
            WarmUp();
        }

        public string ExecutionProvider { get; }

        /// <summary>
        /// 将YV12帧直接缩放为640方形SKImage，执行检测并映射回原视频坐标。
        /// </summary>
        public IReadOnlyList<YoloDetectionBox> DetectPerson(DecodedVideoFrameEventArgs frame)
        {
            ThrowIfDisposed();
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            ImageTransform transform;
            using (var bitmap = CreateInputBitmap(frame, out transform))
            using (var image = SKImage.FromBitmap(bitmap))
            {
                return _yolo
                    .RunObjectDetection(image, _confidenceThreshold, _iouThreshold)
                    .Where(result => result.Label.Index == 0
                                     || string.Equals(
                                         result.Label.Name,
                                         "person",
                                         StringComparison.OrdinalIgnoreCase))
                    .Select(result => MapDetection(result, transform))
                    .Where(result => result.Bounds.Width > 1F && result.Bounds.Height > 1F)
                    .ToList();
            }
        }

        /// <summary>
        /// 释放YoloDotNet及其ONNX Runtime GPU会话。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _yolo.Dispose();
            _disposed = true;
        }

        /// <summary>
        /// 用灰色640图像完成首次CUDA内核、显存和模型缓冲区初始化。
        /// </summary>
        private void WarmUp()
        {
            using (var bitmap = new SKBitmap(
                       new SKImageInfo(
                           InputSize,
                           InputSize,
                           SKColorType.Bgra8888,
                           SKAlphaType.Opaque)))
            {
                bitmap.Erase(new SKColor(114, 114, 114));
                using (var image = SKImage.FromBitmap(bitmap))
                {
                    _yolo.RunObjectDetection(image, _confidenceThreshold, _iouThreshold);
                }
            }
        }

        /// <summary>
        /// 以letterbox方式从YV12平面直接生成模型尺寸BGRA位图，避免全分辨率中间图。
        /// </summary>
        private static unsafe SKBitmap CreateInputBitmap(
            DecodedVideoFrameEventArgs frame,
            out ImageTransform transform)
        {
            var expectedSize = frame.Width * frame.Height * 3 / 2;
            if (frame.Width <= 0
                || frame.Height <= 0
                || frame.Yv12Data == null
                || frame.Yv12Data.Length < expectedSize)
            {
                throw new InvalidOperationException("抽样帧的YV12数据或尺寸无效。");
            }

            var scale = Math.Min((float)InputSize / frame.Width, (float)InputSize / frame.Height);
            var resizedWidth = (int)Math.Round(frame.Width * scale);
            var resizedHeight = (int)Math.Round(frame.Height * scale);
            var padX = (InputSize - resizedWidth) / 2;
            var padY = (InputSize - resizedHeight) / 2;
            transform = new ImageTransform(frame.Width, frame.Height, scale, padX, padY);

            var bitmap = new SKBitmap(
                new SKImageInfo(
                    InputSize,
                    InputSize,
                    SKColorType.Bgra8888,
                    SKAlphaType.Opaque));
            bitmap.Erase(new SKColor(114, 114, 114));

            var destination = (byte*)bitmap.GetPixels().ToPointer();
            var rowBytes = bitmap.RowBytes;
            var yPlaneSize = frame.Width * frame.Height;
            var chromaWidth = frame.Width / 2;
            var vPlaneOffset = yPlaneSize;
            var uPlaneOffset = yPlaneSize + yPlaneSize / 4;

            for (var targetY = 0; targetY < resizedHeight; targetY++)
            {
                var sourceY = Math.Min(frame.Height - 1, (int)(targetY / scale));
                var destinationRow = destination + (targetY + padY) * rowBytes + padX * 4;
                for (var targetX = 0; targetX < resizedWidth; targetX++)
                {
                    var sourceX = Math.Min(frame.Width - 1, (int)(targetX / scale));
                    var luminance = frame.Yv12Data[sourceY * frame.Width + sourceX];
                    var chromaIndex = sourceY / 2 * chromaWidth + sourceX / 2;
                    var chromaV = frame.Yv12Data[vPlaneOffset + chromaIndex];
                    var chromaU = frame.Yv12Data[uPlaneOffset + chromaIndex];
                    var c = Math.Max(0, luminance - 16);
                    var d = chromaU - 128;
                    var e = chromaV - 128;
                    var destinationPixel = destinationRow + targetX * 4;
                    destinationPixel[0] = ClampByte((298 * c + 516 * d + 128) >> 8);
                    destinationPixel[1] = ClampByte((298 * c - 100 * d - 208 * e + 128) >> 8);
                    destinationPixel[2] = ClampByte((298 * c + 409 * e + 128) >> 8);
                    destinationPixel[3] = 255;
                }
            }

            return bitmap;
        }

        /// <summary>
        /// 将YoloDotNet在640输入图上的检测框反变换到原始相机帧。
        /// </summary>
        private static YoloDetectionBox MapDetection(
            ObjectDetection detection,
            ImageTransform transform)
        {
            var sourceLeft = (detection.BoundingBox.Left - transform.PadX) / transform.Scale;
            var sourceTop = (detection.BoundingBox.Top - transform.PadY) / transform.Scale;
            var sourceRight = (detection.BoundingBox.Right - transform.PadX) / transform.Scale;
            var sourceBottom = (detection.BoundingBox.Bottom - transform.PadY) / transform.Scale;
            var bounds = RectangleF.FromLTRB(
                Clamp(sourceLeft, 0F, transform.SourceWidth - 1F),
                Clamp(sourceTop, 0F, transform.SourceHeight - 1F),
                Clamp(sourceRight, 0F, transform.SourceWidth - 1F),
                Clamp(sourceBottom, 0F, transform.SourceHeight - 1F));
            return new YoloDetectionBox(
                detection.Label.Index,
                detection.Label.Name,
                (float)detection.Confidence,
                bounds);
        }

        /// <summary>
        /// 将颜色分量限制到单字节范围。
        /// </summary>
        private static byte ClampByte(int value)
        {
            return (byte)Math.Max(0, Math.Min(255, value));
        }

        /// <summary>
        /// 将模型输出坐标限制在原图边界内。
        /// </summary>
        private static float Clamp(float value, float minimum, float maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        /// <summary>
        /// 防止释放后继续调用GPU会话。
        /// </summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        private sealed class ImageTransform
        {
            /// <summary>
            /// 保存letterbox缩放信息，用于把检测框映射回相机分辨率。
            /// </summary>
            public ImageTransform(
                int sourceWidth,
                int sourceHeight,
                float scale,
                int padX,
                int padY)
            {
                SourceWidth = sourceWidth;
                SourceHeight = sourceHeight;
                Scale = scale;
                PadX = padX;
                PadY = padY;
            }

            public int SourceWidth { get; }

            public int SourceHeight { get; }

            public float Scale { get; }

            public int PadX { get; }

            public int PadY { get; }
        }
    }
}
