using Aidt.Sop.Results;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用AIDT SOP ABI 5客户端向单路Runtime发送BGR图像，并转换为界面可绘制的检测框。
    /// </summary>
    public sealed class AidtDetectionClient : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly AidtSopImageClient _imageClient;
        private readonly HttpClient _runtimeResultClient;
        private readonly string _streamId;
        private long _sequenceNumber;
        private bool _disposed;

        /// <summary>
        /// 建立一条相机专用AIDT长连接，避免不同相机共享Runtime和请求编号。
        /// </summary>
        public AidtDetectionClient(string endpoint, string modelId, string streamId)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new ArgumentException("AIDT端点不能为空。", nameof(endpoint));
            }
            if (string.IsNullOrWhiteSpace(modelId))
            {
                throw new ArgumentException("AIDT模型ID不能为空。", nameof(modelId));
            }
            if (string.IsNullOrWhiteSpace(streamId))
            {
                throw new ArgumentException("AIDT相机流编号不能为空。", nameof(streamId));
            }

            Endpoint = endpoint.Trim();
            ModelId = modelId.Trim();
            _streamId = streamId.Trim();
            _imageClient = new AidtSopImageClient(Endpoint, ModelId);
            _runtimeResultClient = new HttpClient
            {
                BaseAddress = CreateRuntimeResultBaseAddress(Endpoint),
                Timeout = TimeSpan.FromSeconds(2)
            };
        }

        public int AbiVersion => 5;

        public string Endpoint { get; }

        public string ModelId { get; }

        public string VersionId => ModelId;

        public string LastRequestId { get; private set; } = string.Empty;

        public string LastRawResponse { get; private set; } = string.Empty;

        public string ExecutionProvider => string.Format("AIDT SOP {0} / ABI 5", Endpoint);

        /// <summary>
        /// 从相邻Runtime健康端口读取实际注册的模型ID；旧版无model_id时兼容使用version_id。
        /// </summary>
        public static string ReadRegisteredModelId(string endpoint)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new ArgumentException("AIDT端点不能为空。", nameof(endpoint));
            }

            try
            {
                using (var healthClient = new HttpClient
                {
                    BaseAddress = CreateRuntimeResultBaseAddress(endpoint.Trim()),
                    Timeout = TimeSpan.FromSeconds(2)
                })
                {
                    var json = healthClient.GetStringAsync("health").GetAwaiter().GetResult();
                    using (var document = JsonDocument.Parse(json))
                    {
                        JsonElement modelId;
                        if ((!document.RootElement.TryGetProperty("model_id", out modelId)
                             || string.IsNullOrWhiteSpace(modelId.GetString()))
                            && (!document.RootElement.TryGetProperty("version_id", out modelId)
                                || string.IsNullOrWhiteSpace(modelId.GetString())))
                        {
                            throw new InvalidOperationException("健康响应缺少model_id和兼容version_id。响应：" + json);
                        }

                        JsonElement ok;
                        if (document.RootElement.TryGetProperty("ok", out ok)
                            && ok.ValueKind == JsonValueKind.False)
                        {
                            JsonElement health;
                            var healthText = document.RootElement.TryGetProperty("health", out health)
                                ? health.ToString()
                                : "unhealthy";
                            throw new InvalidOperationException(string.Format(
                                "Runtime状态为{0}，尚不能执行模型推理。响应：{1}", healthText, json));
                        }
                        return modelId.GetString().Trim();
                    }
                }
            }
            catch (Exception exception) when (!(exception is ArgumentException))
            {
                throw new InvalidOperationException(string.Format(
                    "无法从AIDT Runtime {0}读取已注册模型ID：{1}", endpoint, exception.Message), exception);
            }
        }

        /// <summary>
        /// 将PlayCtrl输出的YV12帧转换为BGR，携带唯一request_id发送并解析同步检测结果。
        /// </summary>
        public IReadOnlyList<YoloDetectionBox> Detect(
            DecodedVideoFrameEventArgs frame,
            Action<string> requestPrepared = null)
        {
            ThrowIfDisposed();
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            var capture = frame.ReplayCapture?.BeginRequest(frame);
            var hasDetectionArray = false;
            try
            {
                var bgr = ConvertYv12ToBgr(frame);
                // 关闭保存时走原调用路径，不分配记录DTO或序列化结果。
                var detections = capture == null
                    ? DetectBgr(bgr, frame.Width, frame.Height, frame.Width * 3, requestPrepared)
                    : DetectBgr(bgr, frame.Width, frame.Height, frame.Width * 3,
                        requestId =>
                        {
                            capture.RequestId = requestId;
                            requestPrepared?.Invoke(requestId);
                        }, raw => capture.RawResponse = raw ?? string.Empty,
                        hasArray => hasDetectionArray = hasArray);
                // 通用回执缺少detections时只能表示未取得结果，不能伪装成成功零目标。
                capture?.Complete(hasDetectionArray ? "ok" : "error",
                    hasDetectionArray ? null : "AIDT响应缺少detections数组，未取得完整检测结果。");
                return detections;
            }
            catch (Exception exception)
            {
                capture?.Complete("error", exception.Message);
                throw;
            }
        }

        /// <summary>把24位BGR位图发送到AIDT，供单张图片离线诊断复用同一请求与结果解析链路。</summary>
        public IReadOnlyList<YoloDetectionBox> Detect(
            Bitmap bitmap,
            Action<string> requestPrepared = null)
        {
            ThrowIfDisposed();
            if (bitmap == null)
            {
                throw new ArgumentNullException(nameof(bitmap));
            }
            if (bitmap.PixelFormat != PixelFormat.Format24bppRgb)
            {
                throw new InvalidOperationException("离线图片必须转换为24位BGR格式后再发送AIDT。");
            }

            int stride;
            var bgr = CopyBitmapBgr(bitmap, out stride);
            return DetectBgr(bgr, bitmap.Width, bitmap.Height, stride, requestPrepared);
        }

        /// <summary>校验BGR缓冲区并执行AIDT发送、同帧完整结果读取及检测框解析。</summary>
        private IReadOnlyList<YoloDetectionBox> DetectBgr(
            byte[] bgr,
            int width,
            int height,
            int stride,
            Action<string> requestPrepared,
            Action<string> responseReceived = null,
            Action<bool> detectionArrayValidated = null)
        {
            if (width <= 0 || height <= 0 || stride < width * 3 || bgr == null || bgr.Length < stride * height)
            {
                throw new InvalidOperationException("AIDT输入不是有效的BGR24图像。");
            }

            var requestId = CreateRequestId();
            // 在发图前发布request_id，防止汇合器结果先到而原图尚未进入关联缓存。
            requestPrepared?.Invoke(requestId);
            var resultCursor = ReadLatestRuntimeResultCursor();
            string json;
            lock (_syncRoot)
            {
                json = _imageClient.SendBgr(bgr, width, height, stride, requestId);
                responseReceived?.Invoke(json);
                json = ReadFullRuntimeResult(requestId, resultCursor, json);
                // 在应用层解析/过滤之前截取本次原始响应，解析失败同样可追溯。
                responseReceived?.Invoke(json);
                LastRequestId = requestId;
                LastRawResponse = json ?? string.Empty;
            }

            return ParseDetections(json, width, height, requestId, detectionArrayValidated);
        }

        /// <summary>
        /// 关闭单路AIDT连接并阻止后续帧继续发送。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_disposed)
                {
                    return;
                }
                _imageClient.Dispose();
                _runtimeResultClient.Dispose();
                _disposed = true;
            }
        }

        /// <summary>把推理端口转换为相邻的本机结果管理端口，例如51051转换为51052。</summary>
        private static Uri CreateRuntimeResultBaseAddress(string endpoint)
        {
            var uri = new Uri(endpoint.Contains("://", StringComparison.Ordinal)
                ? endpoint
                : "http://" + endpoint);
            return new UriBuilder(uri) { Port = uri.Port + 1, Path = "/" }.Uri;
        }

        /// <summary>在发图前读取Runtime最新游标，确保随后只检索当前帧产生的新结果。</summary>
        private long ReadLatestRuntimeResultCursor()
        {
            try
            {
                var json = _runtimeResultClient.GetStringAsync(
                    "results?after=9223372036854775807&limit=1").GetAwaiter().GetResult();
                using (var document = JsonDocument.Parse(json))
                {
                    JsonElement latest;
                    long cursor;
                    return document.RootElement.TryGetProperty("latest_cursor", out latest)
                           && latest.TryGetInt64(out cursor)
                        ? cursor
                        : 0L;
                }
            }
            catch
            {
                return 0L;
            }
        }

        /// <summary>按request_id从Runtime结果流读取包含keypoints的同帧完整结果，失败时保留通用回执。</summary>
        private string ReadFullRuntimeResult(string requestId, long afterCursor, string fallbackJson)
        {
            for (var attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    var json = _runtimeResultClient.GetStringAsync(string.Format(
                        "results?after={0}&limit=100", afterCursor)).GetAwaiter().GetResult();
                    using (var document = JsonDocument.Parse(json))
                    {
                        JsonElement results;
                        if (document.RootElement.TryGetProperty("results", out results)
                            && results.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in results.EnumerateArray())
                            {
                                JsonElement result;
                                JsonElement returnedRequestId;
                                if (item.TryGetProperty("result", out result)
                                    && result.ValueKind == JsonValueKind.Object
                                    && result.TryGetProperty("request_id", out returnedRequestId)
                                    && string.Equals(returnedRequestId.GetString(), requestId, StringComparison.Ordinal))
                                {
                                    return result.GetRawText();
                                }
                            }
                        }
                    }
                }
                catch
                {
                    return fallbackJson;
                }
                Thread.Sleep(15);
            }
            return fallbackJson;
        }

        /// <summary>
        /// 按相机、UTC毫秒和递增序号生成可追踪且不会重复的帧标识。
        /// </summary>
        private string CreateRequestId()
        {
            var sequence = Interlocked.Increment(ref _sequenceNumber);
            return string.Format(
                "{0}-{1}-{2}",
                _streamId,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                sequence);
        }

        /// <summary>
        /// 按BT.601把YV12的Y、V、U平面转换为AIDT要求的连续BGR24缓冲区。
        /// </summary>
        private static byte[] ConvertYv12ToBgr(DecodedVideoFrameEventArgs frame)
        {
            var width = frame.Width;
            var height = frame.Height;
            var yPlaneLength = width * height;
            var chromaPlaneLength = yPlaneLength / 4;
            var expectedLength = yPlaneLength + chromaPlaneLength * 2;
            if (width <= 0
                || height <= 0
                || (width & 1) != 0
                || (height & 1) != 0
                || frame.Yv12Data == null
                || frame.Yv12Data.Length < expectedLength)
            {
                throw new InvalidOperationException("AIDT输入帧不是有效的偶数尺寸YV12图像。");
            }

            var bgr = new byte[yPlaneLength * 3];
            var vOffset = yPlaneLength;
            var uOffset = yPlaneLength + chromaPlaneLength;
            for (var row = 0; row < height; row++)
            {
                var yRow = row * width;
                var chromaRow = row / 2 * (width / 2);
                for (var column = 0; column < width; column++)
                {
                    var y = frame.Yv12Data[yRow + column] - 16;
                    var chromaIndex = chromaRow + column / 2;
                    var v = frame.Yv12Data[vOffset + chromaIndex] - 128;
                    var u = frame.Yv12Data[uOffset + chromaIndex] - 128;
                    var c = Math.Max(0, y);
                    var output = (yRow + column) * 3;
                    bgr[output] = ClampToByte((298 * c + 516 * u + 128) >> 8);
                    bgr[output + 1] = ClampToByte((298 * c - 100 * u - 208 * v + 128) >> 8);
                    bgr[output + 2] = ClampToByte((298 * c + 409 * v + 128) >> 8);
                }
            }
            return bgr;
        }

        /// <summary>按GDI行跨度复制24位位图，生成AIDT可直接读取的连续BGR缓冲区。</summary>
        private static byte[] CopyBitmapBgr(Bitmap bitmap, out int stride)
        {
            var rectangle = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(rectangle, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                stride = Math.Abs(data.Stride);
                var result = new byte[stride * bitmap.Height];
                for (var row = 0; row < bitmap.Height; row++)
                {
                    var source = IntPtr.Add(data.Scan0, row * data.Stride);
                    Marshal.Copy(source, result, row * stride, stride);
                }
                return result;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        /// <summary>
        /// 解析AIDT同步JSON并校验返回的request_id属于当前发送帧。
        /// </summary>
        private static IReadOnlyList<YoloDetectionBox> ParseDetections(
            string json,
            int imageWidth,
            int imageHeight,
            string expectedRequestId,
            Action<bool> detectionArrayValidated = null)
        {
            using (var document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                JsonElement status;
                if (!root.TryGetProperty("status", out status)
                    || !string.Equals(status.GetString(), "ok", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("AIDT返回异常：" + json);
                }

                JsonElement requestId;
                if (!root.TryGetProperty("request_id", out requestId)
                    || !string.Equals(requestId.GetString(), expectedRequestId, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("AIDT返回的request_id与发送帧不一致。");
                }

                JsonElement detections;
                if (!root.TryGetProperty("detections", out detections)
                    || detections.ValueKind != JsonValueKind.Array)
                {
                    detectionArrayValidated?.Invoke(false);
                    return Array.Empty<YoloDetectionBox>();
                }
                detectionArrayValidated?.Invoke(true);

                var results = new List<YoloDetectionBox>();
                var classId = 0;
                foreach (var detection in detections.EnumerateArray())
                {
                    JsonElement bbox;
                    if (!detection.TryGetProperty("bbox", out bbox)
                        || bbox.ValueKind != JsonValueKind.Array
                        || bbox.GetArrayLength() != 4)
                    {
                        continue;
                    }

                    var left = Clamp(bbox[0].GetSingle(), 0F, imageWidth - 1F);
                    var top = Clamp(bbox[1].GetSingle(), 0F, imageHeight - 1F);
                    var right = Clamp(bbox[2].GetSingle(), 0F, imageWidth - 1F);
                    var bottom = Clamp(bbox[3].GetSingle(), 0F, imageHeight - 1F);
                    if (right - left <= 1F || bottom - top <= 1F)
                    {
                        continue;
                    }

                    JsonElement labelElement;
                    var label = detection.TryGetProperty("label", out labelElement)
                        ? labelElement.ToString()
                        : "target";
                    JsonElement scoreElement;
                    var score = detection.TryGetProperty("score", out scoreElement)
                        ? scoreElement.GetSingle()
                        : 0F;
                    PointF? keypoint;
                    float keypointConfidence;
                    ReadKeypoint(detection, imageWidth, imageHeight, out keypoint, out keypointConfidence);
                    results.Add(new YoloDetectionBox(
                        classId++,
                        label,
                        score,
                        RectangleF.FromLTRB(left, top, right, bottom),
                        keypoint,
                        keypointConfidence));
                }
                return results;
            }
        }

        /// <summary>读取AIDT的keypoints前三项，其中前两项为像素坐标、第三项为关键点概率。</summary>
        private static void ReadKeypoint(
            JsonElement detection,
            int imageWidth,
            int imageHeight,
            out PointF? keypoint,
            out float confidence)
        {
            keypoint = null;
            confidence = 0F;
            JsonElement values;
            if (!detection.TryGetProperty("keypoints", out values)
                || values.ValueKind != JsonValueKind.Array
                || values.GetArrayLength() < 2)
            {
                return;
            }
            float x;
            float y;
            if (!values[0].TryGetSingle(out x) || !values[1].TryGetSingle(out y))
            {
                return;
            }
            if (values.GetArrayLength() >= 3)
            {
                values[2].TryGetSingle(out confidence);
            }
            keypoint = new PointF(
                Clamp(x, 0F, imageWidth - 1F),
                Clamp(y, 0F, imageHeight - 1F));
        }

        /// <summary>
        /// 把整数颜色分量限制到8位无符号范围。
        /// </summary>
        private static byte ClampToByte(int value)
        {
            return (byte)Math.Max(0, Math.Min(255, value));
        }

        /// <summary>
        /// 把AIDT返回坐标限制在原始画面范围内。
        /// </summary>
        private static float Clamp(float value, float minimum, float maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        /// <summary>
        /// 防止AIDT连接释放后继续发送相机帧。
        /// </summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }
    }
}
