using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 通过AIDT正式客户端DLL把相机灰度帧发送给本机接收端，并解析返回的目标框。
    /// </summary>
    public sealed class AidtDetectionClient : IDisposable
    {
        private const int OutputBufferSize = 1024 * 1024;
        private readonly object _syncRoot = new object();
        private readonly byte[] _outputBuffer = new byte[OutputBufferSize];
        private readonly string _modelId;
        private IntPtr _handle;
        private bool _disposed;

        /// <summary>
        /// 校验AIDT ABI并建立一个可由多路相机串行复用的长连接。
        /// </summary>
        public AidtDetectionClient(string endpoint, string modelId)
        {
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                throw new ArgumentException("AIDT端点不能为空。", nameof(endpoint));
            }
            if (string.IsNullOrWhiteSpace(modelId))
            {
                throw new ArgumentException("AIDT模型ID不能为空。", nameof(modelId));
            }

            AbiVersion = AidtNative.aidt_abi_version();
            if (AbiVersion < 3)
            {
                throw new InvalidOperationException(string.Format("AIDT客户端ABI版本过低：{0}，至少需要3。", AbiVersion));
            }

            Endpoint = endpoint.Trim();
            _modelId = modelId.Trim();
            _handle = AidtNative.aidt_open(Endpoint);
            if (_handle == IntPtr.Zero)
            {
                throw new InvalidOperationException("无法连接AIDT接收端：" + Endpoint);
            }
        }

        public int AbiVersion { get; private set; }

        public string Endpoint { get; private set; }

        public string ExecutionProvider
        {
            get { return string.Format("AIDT {0} / ABI {1}", Endpoint, AbiVersion); }
        }

        /// <summary>
        /// 将YV12首个Y平面作为GRAY8发送，并把AIDT像素坐标框映射为现有界面检测框。
        /// </summary>
        public IReadOnlyList<YoloDetectionBox> Detect(DecodedVideoFrameEventArgs frame)
        {
            ThrowIfDisposed();
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            var grayLength = frame.Width * frame.Height;
            if (frame.Width <= 0
                || frame.Height <= 0
                || frame.Yv12Data == null
                || frame.Yv12Data.Length < grayLength)
            {
                throw new InvalidOperationException("AIDT输入帧的YV12亮度平面无效。");
            }

            string json;
            lock (_syncRoot)
            {
                Array.Clear(_outputBuffer, 0, _outputBuffer.Length);
                var jsonLength = AidtNative.aidt_send_image(
                    _handle,
                    frame.Yv12Data,
                    grayLength,
                    frame.Height,
                    frame.Width,
                    frame.Width,
                    AidtNative.PixelGray8,
                    _modelId,
                    _outputBuffer,
                    _outputBuffer.Length);
                if (jsonLength < 0)
                {
                    throw new InvalidOperationException("AIDT发送图像失败，返回码：" + jsonLength);
                }
                if (jsonLength > _outputBuffer.Length)
                {
                    throw new InvalidOperationException("AIDT返回JSON超过1MB缓冲区。");
                }
                json = Encoding.UTF8.GetString(_outputBuffer, 0, jsonLength);
            }

            return ParseDetections(json, frame.Width, frame.Height);
        }

        /// <summary>
        /// 关闭AIDT长连接并释放本地句柄。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            lock (_syncRoot)
            {
                if (_handle != IntPtr.Zero)
                {
                    AidtNative.aidt_close(_handle);
                    _handle = IntPtr.Zero;
                }
                _disposed = true;
            }
        }

        /// <summary>
        /// 解析AIDT标准JSON中的bbox、label和score，并过滤无效或越界框。
        /// </summary>
        private static IReadOnlyList<YoloDetectionBox> ParseDetections(string json, int imageWidth, int imageHeight)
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

                JsonElement detections;
                if (!root.TryGetProperty("detections", out detections)
                    || detections.ValueKind != JsonValueKind.Array)
                {
                    return Array.Empty<YoloDetectionBox>();
                }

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
                    results.Add(new YoloDetectionBox(
                        classId++,
                        label,
                        score,
                        RectangleF.FromLTRB(left, top, right, bottom)));
                }
                return results;
            }
        }

        /// <summary>
        /// 把AIDT返回坐标限制在原始相机画面范围内。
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
            if (_disposed || _handle == IntPtr.Zero)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        private static class AidtNative
        {
            private const string Library = "aidt_client";
            internal const int PixelGray8 = 2;

            /// <summary>读取AIDT客户端二进制接口版本。</summary>
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern int aidt_abi_version();

            /// <summary>连接指定AIDT接收端并返回长连接句柄。</summary>
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
            internal static extern IntPtr aidt_open(
                [MarshalAs(UnmanagedType.LPStr)] string endpoint);

            /// <summary>同步发送一帧内存图像并把检测JSON写入调用方缓冲区。</summary>
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
            internal static extern int aidt_send_image(
                IntPtr handle,
                byte[] data,
                int dataLength,
                int height,
                int width,
                int stride,
                int pixelFormat,
                [MarshalAs(UnmanagedType.LPStr)] string modelId,
                byte[] outJson,
                int outCap);

            /// <summary>关闭AIDT长连接并释放客户端资源。</summary>
            [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
            internal static extern void aidt_close(IntPtr handle);
        }
    }
}
