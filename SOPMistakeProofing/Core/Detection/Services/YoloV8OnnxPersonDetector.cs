using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用YOLOv8 COCO ONNX模型从YV12视频帧中检测person类别。
    /// </summary>
    public sealed class YoloV8OnnxPersonDetector : IDisposable
    {
        private const int InputSize = 640;
        private readonly InferenceSession _session;
        private readonly string _inputName;
        private readonly float _confidenceThreshold;
        private readonly float _iouThreshold;
        private bool _disposed;

        /// <summary>
        /// 加载YOLOv8 ONNX模型并执行一次预热，默认只输出置信度不低于0.25的person。
        /// </summary>
        public YoloV8OnnxPersonDetector(
            string modelPath,
            float confidenceThreshold = 0.25F,
            float iouThreshold = 0.45F)
        {
            if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
            {
                throw new FileNotFoundException("未找到YOLOv8 ONNX模型。", modelPath);
            }

            _confidenceThreshold = confidenceThreshold;
            _iouThreshold = iouThreshold;
            var options = new SessionOptions
            {
                GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL
            };
            _session = new InferenceSession(Path.GetFullPath(modelPath), options);
            _inputName = _session.InputMetadata.Keys.Single();
            WarmUp();
        }

        /// <summary>
        /// 将一帧YV12图像预处理、推理、解析并返回完成NMS的person检测框。
        /// </summary>
        public IReadOnlyList<YoloDetectionBox> DetectPerson(DecodedVideoFrameEventArgs frame)
        {
            ThrowIfDisposed();
            if (frame == null)
            {
                throw new ArgumentNullException("frame");
            }

            ImageTransform transform;
            var input = CreateInputTensor(frame, out transform);
            using (var outputs = _session.Run(
                new[] { NamedOnnxValue.CreateFromTensor(_inputName, input) }))
            {
                var output = outputs.First().AsTensor<float>();
                return ApplyNms(
                    DecodePersonDetections(output, transform),
                    _iouThreshold);
            }
        }

        /// <summary>
        /// 释放ONNX Runtime推理会话和本地模型资源。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _session.Dispose();
            _disposed = true;
        }

        /// <summary>
        /// 使用灰色图像执行一次前向推理，提前完成模型图优化和内存初始化。
        /// </summary>
        private void WarmUp()
        {
            var tensor = new DenseTensor<float>(new[] { 1, 3, InputSize, InputSize });
            for (var index = 0; index < tensor.Length; index++)
            {
                tensor.Buffer.Span[index] = 114F / 255F;
            }

            using (var outputs = _session.Run(
                new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) }))
            {
                outputs.First().AsTensor<float>();
            }
        }

        /// <summary>
        /// 按YOLO letterbox规则把YV12帧转换为640x640归一化RGB CHW张量。
        /// </summary>
        private static DenseTensor<float> CreateInputTensor(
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

            var tensor = new DenseTensor<float>(new[] { 1, 3, InputSize, InputSize });
            var yPlaneSize = frame.Width * frame.Height;
            var chromaWidth = frame.Width / 2;
            var vPlaneOffset = yPlaneSize;
            var uPlaneOffset = yPlaneSize + yPlaneSize / 4;
            var paddingValue = 114F / 255F;

            for (var targetY = 0; targetY < InputSize; targetY++)
            {
                for (var targetX = 0; targetX < InputSize; targetX++)
                {
                    if (targetX < padX
                        || targetX >= padX + resizedWidth
                        || targetY < padY
                        || targetY >= padY + resizedHeight)
                    {
                        tensor[0, 0, targetY, targetX] = paddingValue;
                        tensor[0, 1, targetY, targetX] = paddingValue;
                        tensor[0, 2, targetY, targetX] = paddingValue;
                        continue;
                    }

                    var sourceX = Math.Min(frame.Width - 1, (int)((targetX - padX) / scale));
                    var sourceY = Math.Min(frame.Height - 1, (int)((targetY - padY) / scale));
                    var luminance = frame.Yv12Data[sourceY * frame.Width + sourceX];
                    var chromaIndex = sourceY / 2 * chromaWidth + sourceX / 2;
                    var chromaV = frame.Yv12Data[vPlaneOffset + chromaIndex];
                    var chromaU = frame.Yv12Data[uPlaneOffset + chromaIndex];

                    var c = Math.Max(0, luminance - 16);
                    var d = chromaU - 128;
                    var e = chromaV - 128;
                    var red = ClampByte((298 * c + 409 * e + 128) >> 8);
                    var green = ClampByte((298 * c - 100 * d - 208 * e + 128) >> 8);
                    var blue = ClampByte((298 * c + 516 * d + 128) >> 8);
                    tensor[0, 0, targetY, targetX] = red / 255F;
                    tensor[0, 1, targetY, targetX] = green / 255F;
                    tensor[0, 2, targetY, targetX] = blue / 255F;
                }
            }

            return tensor;
        }

        /// <summary>
        /// 从标准1x84x8400 YOLOv8输出中提取COCO类别0并映射回原视频坐标。
        /// </summary>
        private List<YoloDetectionBox> DecodePersonDetections(
            Tensor<float> output,
            ImageTransform transform)
        {
            if (output.Dimensions.Length != 3
                || output.Dimensions[0] != 1
                || output.Dimensions[1] != 84)
            {
                throw new InvalidOperationException(
                    "模型输出不是标准YOLOv8 COCO 1x84xN格式。");
            }

            var detections = new List<YoloDetectionBox>();
            var predictionCount = output.Dimensions[2];
            for (var index = 0; index < predictionCount; index++)
            {
                var confidence = output[0, 4, index];
                if (confidence < _confidenceThreshold)
                {
                    continue;
                }

                var centerX = output[0, 0, index];
                var centerY = output[0, 1, index];
                var width = output[0, 2, index];
                var height = output[0, 3, index];
                var left = (centerX - width / 2F - transform.PadX) / transform.Scale;
                var top = (centerY - height / 2F - transform.PadY) / transform.Scale;
                var right = (centerX + width / 2F - transform.PadX) / transform.Scale;
                var bottom = (centerY + height / 2F - transform.PadY) / transform.Scale;
                var bounds = RectangleF.FromLTRB(
                    Clamp(left, 0F, transform.SourceWidth - 1F),
                    Clamp(top, 0F, transform.SourceHeight - 1F),
                    Clamp(right, 0F, transform.SourceWidth - 1F),
                    Clamp(bottom, 0F, transform.SourceHeight - 1F));
                if (bounds.Width > 1F && bounds.Height > 1F)
                {
                    detections.Add(new YoloDetectionBox(0, "person", confidence, bounds));
                }
            }

            return detections;
        }

        /// <summary>
        /// 按置信度排序执行person类别非极大值抑制，删除重复框。
        /// </summary>
        private static IReadOnlyList<YoloDetectionBox> ApplyNms(
            IEnumerable<YoloDetectionBox> candidates,
            float iouThreshold)
        {
            var selected = new List<YoloDetectionBox>();
            foreach (var candidate in candidates.OrderByDescending(item => item.Confidence))
            {
                if (selected.All(item => CalculateIou(item.Bounds, candidate.Bounds) < iouThreshold))
                {
                    selected.Add(candidate);
                }
            }

            return selected;
        }

        /// <summary>
        /// 计算两个检测矩形的交并比。
        /// </summary>
        private static float CalculateIou(RectangleF first, RectangleF second)
        {
            var intersectionWidth = Math.Max(
                0F,
                Math.Min(first.Right, second.Right) - Math.Max(first.Left, second.Left));
            var intersectionHeight = Math.Max(
                0F,
                Math.Min(first.Bottom, second.Bottom) - Math.Max(first.Top, second.Top));
            var intersection = intersectionWidth * intersectionHeight;
            var union = first.Width * first.Height + second.Width * second.Height - intersection;
            return union <= 0F ? 0F : intersection / union;
        }

        /// <summary>
        /// 将整数颜色分量限制到0至255。
        /// </summary>
        private static int ClampByte(int value)
        {
            return Math.Max(0, Math.Min(255, value));
        }

        /// <summary>
        /// 将浮点坐标限制到指定范围。
        /// </summary>
        private static float Clamp(float value, float minimum, float maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        /// <summary>
        /// 防止释放后继续调用ONNX Runtime。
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
            /// 保存letterbox缩放参数，用于把模型输出映射回原视频尺寸。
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

            public int SourceWidth { get; private set; }

            public int SourceHeight { get; private set; }

            public float Scale { get; private set; }

            public int PadX { get; private set; }

            public int PadY { get; private set; }
        }
    }
}
