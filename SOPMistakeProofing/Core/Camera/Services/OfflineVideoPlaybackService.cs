using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 使用项目自带的PlayCtrl播放本地视频，并按固定节拍输出容量独立的YV12帧。
    /// </summary>
    public sealed class OfflineVideoPlaybackService : IDisposable
    {
        internal const int SampleIntervalMilliseconds = 200;
        private readonly object _playerSync = new object();
        private readonly object _overlaySync = new object();
        private readonly HikvisionPlayCtrlNative.DecodeCallback _decodeCallback;
        private readonly HikvisionPlayCtrlNative.DrawCallback _drawCallback;
        private readonly HikvisionPlayCtrlNative.FileEndCallback _fileEndCallback;
        private List<YoloDetectionBox> _overlayDetections = new List<YoloDetectionBox>();
        private List<SopHoleOverlayItem> _sopHoleOverlays = new List<SopHoleOverlayItem>();
        private PointF? _overlayGunTip;
        private DateTime _overlayGunTipUpdatedAtUtc;
        private int _overlaySourceWidth;
        private int _overlaySourceHeight;
        private int _playPort = -1;
        private int _lastSampleTimestamp = int.MinValue;
        private bool _disposed;

        /// <summary>固定保存原生回调委托，避免播放期间被垃圾回收。</summary>
        public OfflineVideoPlaybackService()
        {
            _decodeCallback = HandleDecodedFrame;
            _drawCallback = DrawDetectionOverlay;
            _fileEndCallback = HandleFileEnd;
        }

        public event EventHandler<DecodedVideoFrameEventArgs> FrameSampled;

        public event EventHandler PlaybackEnded;

        public bool IsPlaying { get { return _playPort >= 0; } }

        /// <summary>按原始速度打开本地视频并将画面渲染到指定WinForms窗口。</summary>
        public void Start(string filePath, IntPtr playWindowHandle)
        {
            ThrowIfDisposed();
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                throw new FileNotFoundException("离线测试视频不存在。", filePath);
            }
            if (playWindowHandle == IntPtr.Zero)
            {
                throw new ArgumentException("视频显示窗口句柄无效。", nameof(playWindowHandle));
            }

            Stop();
            var port = -1;
            if (!HikvisionPlayCtrlNative.PlayM4_GetPort(ref port))
            {
                throw new InvalidOperationException("PlayCtrl申请播放端口失败。");
            }

            try
            {
                if (!HikvisionPlayCtrlNative.PlayM4_OpenFile(port, filePath))
                {
                    throw CreatePlayerException(port, "打开离线视频失败");
                }
                if (!HikvisionPlayCtrlNative.PlayM4_SetDecCallBackEx(port, _decodeCallback, IntPtr.Zero, 0))
                {
                    throw CreatePlayerException(port, "注册离线视频解码回调失败");
                }
                if (!HikvisionPlayCtrlNative.PlayM4_RegisterDrawFun(port, _drawCallback, 0))
                {
                    throw CreatePlayerException(port, "注册离线检测框绘制回调失败");
                }
                if (!HikvisionPlayCtrlNative.PlayM4_SetFileEndCallback(port, _fileEndCallback, IntPtr.Zero))
                {
                    throw CreatePlayerException(port, "注册离线视频结束回调失败");
                }

                lock (_playerSync)
                {
                    _playPort = port;
                    _lastSampleTimestamp = int.MinValue;
                }
                if (!HikvisionPlayCtrlNative.PlayM4_Play(port, playWindowHandle))
                {
                    throw CreatePlayerException(port, "启动离线视频播放失败");
                }
            }
            catch
            {
                lock (_playerSync)
                {
                    _playPort = -1;
                }
                HikvisionPlayCtrlNative.PlayM4_Stop(port);
                HikvisionPlayCtrlNative.PlayM4_CloseFile(port);
                HikvisionPlayCtrlNative.PlayM4_FreePort(port);
                throw;
            }
        }

        /// <summary>替换下一帧需要绘制的虚拟检测框，不在原生绘图回调中执行检测。</summary>
        public void UpdateDetectionOverlay(IEnumerable<YoloDetectionBox> detections, int sourceWidth, int sourceHeight)
        {
            lock (_overlaySync)
            {
                _overlayDetections = detections == null
                    ? new List<YoloDetectionBox>()
                    : new List<YoloDetectionBox>(detections);
                _overlaySourceWidth = sourceWidth;
                _overlaySourceHeight = sourceHeight;
            }
        }

        /// <summary>更新AIDT枪嘴十字交叉点；该点独立于通用目标矩形框绘制。</summary>
        public void UpdateGunTipOverlay(PointF? gunTip, int sourceWidth, int sourceHeight)
        {
            lock (_overlaySync)
            {
                _overlayGunTip = gunTip;
                _overlayGunTipUpdatedAtUtc = gunTip.HasValue ? DateTime.UtcNow : DateTime.MinValue;
                if (sourceWidth > 0 && sourceHeight > 0)
                {
                    _overlaySourceWidth = sourceWidth;
                    _overlaySourceHeight = sourceHeight;
                }
            }
        }

        /// <summary>
        /// 原子替换离线画面的映射孔位状态，不改变视频播放和200ms抽帧节拍。
        /// </summary>
        public void UpdateSopHoleOverlay(
            IEnumerable<SopHoleOverlayItem> overlayItems,
            int sourceWidth,
            int sourceHeight)
        {
            lock (_overlaySync)
            {
                _sopHoleOverlays = (overlayItems ?? new SopHoleOverlayItem[0])
                    .Where(item => item != null)
                    .Select(item => item.Clone())
                    .ToList();
                if (sourceWidth > 0 && sourceHeight > 0)
                {
                    _overlaySourceWidth = sourceWidth;
                    _overlaySourceHeight = sourceHeight;
                }
            }
        }

        /// <summary>停止本地视频、关闭文件并释放PlayCtrl端口。</summary>
        public void Stop()
        {
            int port;
            lock (_playerSync)
            {
                port = _playPort;
                _playPort = -1;
                _lastSampleTimestamp = int.MinValue;
            }
            if (port < 0)
            {
                return;
            }

            HikvisionPlayCtrlNative.PlayM4_Stop(port);
            HikvisionPlayCtrlNative.PlayM4_CloseFile(port);
            HikvisionPlayCtrlNative.PlayM4_FreePort(port);
            UpdateDetectionOverlay(null, 0, 0);
            UpdateGunTipOverlay(null, 0, 0);
            UpdateSopHoleOverlay(null, 0, 0);
        }

        /// <summary>按视频时间戳每200毫秒复制一帧，避免在原生解码线程中积压检测任务。</summary>
        private void HandleDecodedFrame(int port, IntPtr buffer, int size, ref HikvisionPlayCtrlNative.FrameInfo frameInfo, int reserved1, int reserved2)
        {
            if (frameInfo.Type != HikvisionPlayCtrlNative.FrameTypeYv12 || frameInfo.Width <= 0 || frameInfo.Height <= 0)
            {
                return;
            }

            lock (_playerSync)
            {
                if (port != _playPort)
                {
                    return;
                }
                if (_lastSampleTimestamp != int.MinValue
                    && frameInfo.Timestamp >= _lastSampleTimestamp
                    && frameInfo.Timestamp - _lastSampleTimestamp < SampleIntervalMilliseconds)
                {
                    return;
                }
                _lastSampleTimestamp = frameInfo.Timestamp;
            }

            var expectedSize = frameInfo.Width * frameInfo.Height * 3 / 2;
            if (buffer == IntPtr.Zero || size < expectedSize)
            {
                return;
            }

            var frameData = new byte[expectedSize];
            Marshal.Copy(buffer, frameData, 0, expectedSize);
            var handler = FrameSampled;
            if (handler != null)
            {
                handler(this, new DecodedVideoFrameEventArgs(
                    frameData,
                    frameInfo.Width,
                    frameInfo.Height,
                    DateTime.UnixEpoch.AddMilliseconds(Math.Max(0, frameInfo.Timestamp))));
            }
        }

        /// <summary>将虚拟目标框从原始视频坐标映射到当前播放窗口。</summary>
        private void DrawDetectionOverlay(int port, IntPtr deviceContext, int userData)
        {
            if (deviceContext == IntPtr.Zero)
            {
                return;
            }

            List<YoloDetectionBox> detections;
            List<SopHoleOverlayItem> holeOverlays;
            int sourceWidth;
            int sourceHeight;
            PointF? gunTip;
            lock (_overlaySync)
            {
                detections = new List<YoloDetectionBox>(_overlayDetections);
                // 更新时已经深复制为不可变快照；绘制帧只复制列表引用，避免视频帧率下反复分配多边形。
                holeOverlays = new List<SopHoleOverlayItem>(_sopHoleOverlays);
                sourceWidth = _overlaySourceWidth;
                sourceHeight = _overlaySourceHeight;
                gunTip = _overlayGunTip;
                if (gunTip.HasValue && DateTime.UtcNow - _overlayGunTipUpdatedAtUtc > TimeSpan.FromMilliseconds(800))
                {
                    gunTip = null;
                }
            }
            if ((detections.Count == 0 && holeOverlays.Count == 0 && !gunTip.HasValue)
                || sourceWidth <= 0
                || sourceHeight <= 0)
            {
                return;
            }

            using (var graphics = Graphics.FromHdc(deviceContext))
            using (var pen = new Pen(Color.DeepSkyBlue, 3F))
            using (var font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold))
            using (var textBrush = new SolidBrush(Color.White))
            using (var labelBrush = new SolidBrush(Color.FromArgb(190, 22, 88, 125)))
            using (var crossPen = new Pen(Color.OrangeRed, 3F))
            {
                var clip = graphics.VisibleClipBounds;
                var scaleX = Math.Max(1F, clip.Width) / sourceWidth;
                var scaleY = Math.Max(1F, clip.Height) / sourceHeight;
                SopHoleOverlayRenderer.Draw(graphics, holeOverlays, scaleX, scaleY);
                foreach (var detection in detections)
                {
                    var rectangle = new RectangleF(
                        detection.Bounds.X * scaleX,
                        detection.Bounds.Y * scaleY,
                        detection.Bounds.Width * scaleX,
                        detection.Bounds.Height * scaleY);
                    graphics.DrawRectangle(pen, rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);
                    var label = string.Format("{0} {1:0.00}", detection.Label, detection.Confidence);
                    var labelSize = graphics.MeasureString(label, font);
                    var labelTop = Math.Max(0F, rectangle.Top - labelSize.Height);
                    graphics.FillRectangle(labelBrush, rectangle.Left, labelTop, labelSize.Width + 6F, labelSize.Height);
                    graphics.DrawString(label, font, textBrush, rectangle.Left + 3F, labelTop);
                }
                if (gunTip.HasValue)
                {
                    var x = gunTip.Value.X * scaleX;
                    var y = gunTip.Value.Y * scaleY;
                    const float radius = 22F;
                    graphics.DrawLine(crossPen, x - radius, y, x + radius, y);
                    graphics.DrawLine(crossPen, x, y - radius, x, y + radius);
                    graphics.DrawEllipse(crossPen, x - 6F, y - 6F, 12F, 12F);
                }
            }
        }

        /// <summary>把原生播放结束通知转发给窗体，由UI线程负责停止和释放。</summary>
        private void HandleFileEnd(int port, IntPtr userData)
        {
            var handler = PlaybackEnded;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        /// <summary>创建包含PlayCtrl错误码的异常，便于现场定位视频兼容问题。</summary>
        private static InvalidOperationException CreatePlayerException(int port, string message)
        {
            return new InvalidOperationException(string.Format(
                "{0}，PlayCtrl错误码：{1}。",
                message,
                HikvisionPlayCtrlNative.PlayM4_GetLastError(port)));
        }

        /// <summary>阻止已经释放的播放器再次启动。</summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(OfflineVideoPlaybackService));
            }
        }

        /// <summary>停止播放并释放播放器持有的资源。</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            Stop();
            _disposed = true;
        }
    }
}
