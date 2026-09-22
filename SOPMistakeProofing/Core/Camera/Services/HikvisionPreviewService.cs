using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Replay;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 管理海康设备登录、PlayCtrl实时解码、窗口预览、抽帧和检测框绘制生命周期。
    /// </summary>
    public sealed class HikvisionPreviewService : IDisposable
    {
        private const uint NetDvrSystemHeader = 1;
        private const uint NetDvrStreamData = 2;
        private const uint Stream3Gpp = 2;
        private const long SampleIntervalTicks = TimeSpan.TicksPerMillisecond;

        private static readonly object SdkSync = new object();
        private static int _sdkReferenceCount;
        private readonly object _playerSync = new object();
        private readonly object _overlaySync = new object();
        private readonly object _latestFrameSync = new object();
        private readonly ManualResetEventSlim _playerReady = new ManualResetEventSlim(false);
        private readonly HikvisionNetSdkNative.RealDataCallback _realDataCallback;
        private readonly HikvisionPlayCtrlNative.DecodeCallback _decodeCallback;
        private readonly HikvisionPlayCtrlNative.DrawCallback _drawCallback;
        private List<YoloDetectionBox> _overlayDetections = new List<YoloDetectionBox>();
        private List<SopHoleOverlayItem> _sopHoleOverlays = new List<SopHoleOverlayItem>();
        private PointF? _overlayGunTip;
        private DateTime _overlayGunTipUpdatedAtUtc;
        private int _overlaySourceWidth;
        private int _overlaySourceHeight;
        private int _userId = -1;
        private int _realHandle = -1;
        private int _playPort = -1;
        private int _channel;
        private HikCameraParameterInfo _connectedConfiguration;
        private string _recordingFilePath = string.Empty;
        private string _streamSessionId = string.Empty;
        private ReplayCaptureSession _replayCapture;
        private long _latestStreamTimestampMs;
        private long _latestStreamFrameNumber;
        private long _latestFrameClockTicks;
        private byte[] _latestDecodedFrame;
        private DateTime _latestFrameCapturedAtUtc;
        private long _lastSampleTicks;
        private IntPtr _playWindowHandle;
        private IntPtr _renderWindowHandle;
        private int _renderX = int.MinValue;
        private int _renderY = int.MinValue;
        private int _renderWidth;
        private int _renderHeight;
        private Exception _playerStartupException;
        private bool _sdkInitialized;
        private bool _disposed;

        /// <summary>
        /// 固定保存原生回调委托，避免预览期间被垃圾回收器释放。
        /// </summary>
        public HikvisionPreviewService()
        {
            _realDataCallback = HandleRealData;
            _decodeCallback = HandleDecodedFrame;
            _drawCallback = DrawDetectionOverlay;
        }

        public event EventHandler<DecodedVideoFrameEventArgs> FrameSampled;

        public bool IsPreviewing { get { return _realHandle >= 0 && _playPort >= 0; } }

        public bool IsConnected { get { return _userId >= 0; } }

        public bool IsRecording { get { return !string.IsNullOrWhiteSpace(_recordingFilePath); } }

        public string RecordingFilePath { get { return _recordingFilePath; } }

        public int LastFrameWidth { get; private set; }

        public int LastFrameHeight { get; private set; }

        /// <summary>
        /// 仅初始化SDK并登录相机，不申请实时码流或创建预览窗口。
        /// </summary>
        public void Connect(HikCameraParameterInfo configuration)
        {
            ThrowIfDisposed();
            ValidateDeviceConfiguration(configuration);
            if (IsConnected && IsSameConnectedDevice(configuration))
            {
                return;
            }

            StopPreview();
            EnsureSdkInitialized();
            var deviceInfo = CreateDeviceInfo();
            _userId = HikvisionNetSdkNative.NET_DVR_Login_V30(
                configuration.DeviceAddress,
                configuration.DevicePort,
                configuration.UserName,
                configuration.Password,
                ref deviceInfo);
            if (_userId < 0)
            {
                throw CreateSdkException("登录相机失败");
            }

            _connectedConfiguration = configuration.Clone();
        }

        /// <summary>
        /// 使用已有登录会话启动码流回调，并等待PlayCtrl成功渲染到目标窗口。
        /// </summary>
        public void StartPreview(HikCameraParameterInfo configuration, IntPtr playWindowHandle)
        {
            ThrowIfDisposed();
            ValidateConfiguration(configuration, playWindowHandle);
            StopStreaming();
            Connect(configuration);

            _playWindowHandle = playWindowHandle;
            _channel = configuration.Channel;
            CreateRenderWindow();
            _playerStartupException = null;
            _playerReady.Reset();
            Interlocked.Exchange(ref _lastSampleTicks, 0);
            lock (_latestFrameSync)
            {
                _latestDecodedFrame = null;
                _latestFrameCapturedAtUtc = DateTime.MinValue;
                LastFrameWidth = 0;
                LastFrameHeight = 0;
            }

            var previewInfo = CreatePreviewInfo(configuration);
            _realHandle = HikvisionNetSdkNative.NET_DVR_RealPlay_V40(
                _userId,
                ref previewInfo,
                _realDataCallback,
                IntPtr.Zero);
            if (_realHandle < 0)
            {
                var exception = CreateSdkException("启动实时码流失败");
                DestroyRenderWindow();
                throw exception;
            }

            if (!_playerReady.Wait(5000))
            {
                StopStreaming();
                throw new InvalidOperationException("已连接相机，但5秒内未收到可解码视频系统头。");
            }

            if (_playerStartupException != null)
            {
                var exception = _playerStartupException;
                StopStreaming();
                throw exception;
            }
        }

        /// <summary>
        /// 原子替换当前绘制结果，使下一显示帧使用最新检测框。
        /// </summary>
        public void UpdateDetectionOverlay(
            IEnumerable<YoloDetectionBox> detections,
            int sourceWidth,
            int sourceHeight)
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

        /// <summary>更新AIDT枪嘴十字交叉点；业务判断和显示均使用这个点而非目标框。</summary>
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
        /// 原子替换当前映射孔位状态，使PlayCtrl直接绘制灰、黄、绿、红孔位轮廓。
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

        /// <summary>
        /// 清除所有检测框，防止停止检测后保留过期结果。
        /// </summary>
        public void ClearDetectionOverlay()
        {
            UpdateDetectionOverlay(null, 0, 0);
            UpdateGunTipOverlay(null, 0, 0);
            UpdateSopHoleOverlay(null, 0, 0);
        }

        /// <summary>
        /// 复制最新解码帧和同帧接收时间；允许断流后读取有效缓存，返回位图由调用方释放。
        /// </summary>
        public Bitmap CaptureLatestFrameBitmap(out DateTime capturedAtUtc)
        {
            ThrowIfDisposed();
            byte[] frameData;
            int width;
            int height;
            lock (_latestFrameSync)
            {
                if (_latestDecodedFrame == null || LastFrameWidth <= 0 || LastFrameHeight <= 0)
                {
                    throw new InvalidOperationException("尚未收到可保存工件结束效果图的解码画面。");
                }

                frameData = (byte[])_latestDecodedFrame.Clone();
                width = LastFrameWidth;
                height = LastFrameHeight;
                capturedAtUtc = _latestFrameCapturedAtUtc;
            }

            return ConvertYv12ToBitmap(frameData, width, height);
        }

        /// <summary>
        /// 抓取 PlayCtrl 最新解码画面并保存为 BMP 文件，兼容码流回调预览模式。
        /// </summary>
        public string CaptureSnapshot(string filePath)
        {
            ThrowIfDisposed();
            EnsurePreviewIsRunning();
            EnsureOutputDirectory(filePath);

            byte[] frameData;
            int width;
            int height;
            lock (_latestFrameSync)
            {
                if (_latestDecodedFrame == null || LastFrameWidth <= 0 || LastFrameHeight <= 0)
                {
                    throw new InvalidOperationException("尚未收到可抓拍的解码画面。");
                }

                frameData = (byte[])_latestDecodedFrame.Clone();
                width = LastFrameWidth;
                height = LastFrameHeight;
            }

            using (var bitmap = ConvertYv12ToBitmap(frameData, width, height))
            {
                bitmap.Save(filePath, ImageFormat.Bmp);
            }

            return filePath;
        }

        /// <summary>
        /// 开始把当前预览的原始压缩码流保存到本地 MP4 文件，不执行二次编码。
        /// </summary>
        public void StartRecording(string filePath)
        {
            StartRecording(filePath, false);
        }

        /// <summary>保存原始码流，并按显式开关为此次录像创建独立后台AIDT记录。</summary>
        public void StartRecording(string filePath, bool saveAidtReplayData,
            string replaySessionId = null, string cameraId = null, Action<string> replayWarning = null)
        {
            ThrowIfDisposed();
            EnsurePreviewIsRunning();
            if (IsRecording)
            {
                throw new InvalidOperationException("当前相机已经在录像。");
            }

            EnsureOutputDirectory(filePath);
            var recordingStartedUtc = DateTime.UtcNow;
            var recordingStartedClock = Stopwatch.GetTimestamp();
            HikvisionNetSdkNative.NET_DVR_MakeKeyFrame(_userId, _channel);
            if (!HikvisionNetSdkNative.NET_DVR_SaveRealData_V30(_realHandle, Stream3Gpp, filePath))
            {
                throw CreateSdkException("开始保存标准 MP4 录像失败");
            }

            _recordingFilePath = filePath;
            if (saveAidtReplayData)
            {
                try
                {
                    long? anchorTimestamp, anchorFrameNumber, anchorClockTicks;
                    lock (_latestFrameSync)
                    {
                        // 同一把锁复制三项锚，避免起录与解码并发时混入不同帧。
                        anchorTimestamp = _latestFrameClockTicks == 0 ? null : _latestStreamTimestampMs;
                        anchorFrameNumber = _latestFrameClockTicks == 0 ? null : _latestStreamFrameNumber;
                        anchorClockTicks = _latestFrameClockTicks == 0 ? null : _latestFrameClockTicks;
                    }
                    // 起录调用时间只作为估算锚；不冒充文件第一帧时间。
                    _replayCapture = new ReplayCaptureSession(filePath, new ReplayRecordingHeader
                    {
                        SessionId = replaySessionId ?? Guid.NewGuid().ToString("N"),
                        CameraId = cameraId ?? string.Empty,
                        VideoFileName = Path.GetFileName(filePath),
                        ClockSessionId = ReplayCaptureSession.ClockSessionId,
                        ClockFrequency = Stopwatch.Frequency,
                        StartedClockTicks = recordingStartedClock,
                        StartedUtc = recordingStartedUtc,
                        StreamSessionId = _streamSessionId,
                        AnchorStreamTimestampMs = anchorTimestamp,
                        AnchorFrameNumber = anchorFrameNumber,
                        AnchorClockTicks = anchorClockTicks
                    }, replayWarning);
                }
                catch (Exception exception)
                {
                    // 记录初始化失败不得改变已成功启动的原始录像。
                    Trace.TraceWarning("AIDT回放记录初始化失败：" + exception.Message);
                    _ = System.Threading.Tasks.Task.Run(() =>
                    {
                        try { replayWarning?.Invoke("AIDT回放记录初始化失败：" + exception.Message); }
                        catch { /* 告警不得影响相机录像。 */ }
                    });
                }
            }
        }

        /// <summary>
        /// 停止当前录像并完成文件封装，返回刚刚保存的本地文件路径。
        /// </summary>
        public string StopRecording()
        {
            return StopRecordingCore(true);
        }

        /// <summary>
        /// 停止实时码流但保留设备登录；按需保留PlayCtrl窗口中的最后一帧。
        /// </summary>
        public void StopStreaming(bool preserveLastFrame = false)
        {
            StopRecordingCore(false);
            if (_realHandle >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_StopRealPlay(_realHandle);
                _realHandle = -1;
            }

            if (!preserveLastFrame)
            {
                lock (_playerSync)
                {
                    CleanupPlayerCore();
                }
                _playWindowHandle = IntPtr.Zero;
                DestroyRenderWindow();
            }
            ClearDetectionOverlay();
        }

        /// <summary>
        /// 停止码流并注销设备；用于配置切换、故障隔离和资源释放。
        /// </summary>
        public void StopPreview(bool preserveLastFrame = false)
        {
            StopStreaming(preserveLastFrame);

            if (_userId >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_Logout(_userId);
                _userId = -1;
            }
            _connectedConfiguration = null;
        }

        /// <summary>
        /// 释放预览、登录、播放端口、同步对象和HCNetSDK全局资源。
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            StopPreview();
            if (_sdkInitialized)
            {
                ReleaseSdk();
            }

            _playerReady.Dispose();
            _disposed = true;
        }

        /// <summary>
        /// 处理HCNetSDK系统头和压缩码流，并将数据送入PlayCtrl解码器。
        /// </summary>
        private void HandleRealData(
            int realHandle,
            uint dataType,
            IntPtr buffer,
            uint bufferSize,
            IntPtr userData)
        {
            try
            {
                if (dataType == NetDvrSystemHeader)
                {
                    InitializePlayer(buffer, bufferSize);
                    return;
                }

                if ((dataType == NetDvrStreamData || dataType > NetDvrStreamData) && bufferSize > 0)
                {
                    FeedStreamData(buffer, bufferSize);
                }
            }
            catch (Exception exception)
            {
                _playerStartupException = exception;
                _playerReady.Set();
            }
        }

        /// <summary>
        /// 根据码流系统头初始化PlayCtrl端口、解码回调、绘图回调和窗口播放。
        /// </summary>
        private void InitializePlayer(IntPtr systemHeader, uint headerSize)
        {
            if (headerSize == 0)
            {
                throw new InvalidOperationException("相机返回的视频系统头为空。");
            }

            lock (_playerSync)
            {
                if (_playPort >= 0)
                {
                    _playerReady.Set();
                    return;
                }

                var port = -1;
                if (!HikvisionPlayCtrlNative.PlayM4_GetPort(ref port))
                {
                    throw new InvalidOperationException("PlayCtrl申请播放端口失败。");
                }

                _playPort = port;
                _streamSessionId = Guid.NewGuid().ToString("N");
                lock (_latestFrameSync)
                {
                    _latestFrameClockTicks = 0;
                    _latestStreamTimestampMs = 0;
                    _latestStreamFrameNumber = 0;
                }
                try
                {
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_SetStreamOpenMode(port, HikvisionPlayCtrlNative.StreamRealtime),
                        "设置实时流模式");
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_OpenStream(port, systemHeader, headerSize, 2 * 1024 * 1024),
                        "打开实时码流");
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_SetDisplayBuf(port, 1),
                        "设置低延迟显示缓冲");
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_SetDecCallBackEx(port, _decodeCallback, IntPtr.Zero, 0),
                        "注册解码回调");
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_RegisterDrawFun(port, _drawCallback, 0),
                        "注册检测框绘图回调");
                    EnsurePlayerCall(
                        HikvisionPlayCtrlNative.PlayM4_Play(port, _renderWindowHandle),
                        "启动窗口播放");
                    _playerReady.Set();
                }
                catch
                {
                    CleanupPlayerCore();
                    throw;
                }
            }
        }

        /// <summary>
        /// 把压缩码流输入PlayCtrl；短暂拥塞时有限重试，避免无限阻塞SDK回调。
        /// </summary>
        private void FeedStreamData(IntPtr buffer, uint bufferSize)
        {
            var port = Volatile.Read(ref _playPort);
            if (port < 0)
            {
                return;
            }

            for (var retry = 0; retry < 5; retry++)
            {
                if (HikvisionPlayCtrlNative.PlayM4_InputData(port, buffer, bufferSize))
                {
                    return;
                }

                Thread.Sleep(1);
            }
        }

        /// <summary>
        /// 从YV12解码回调中按相机实际帧率复制帧，并立即通知后台推理层。
        /// </summary>
        private void HandleDecodedFrame(
            int port,
            IntPtr buffer,
            int size,
            ref HikvisionPlayCtrlNative.FrameInfo frameInfo,
            int reserved1,
            int reserved2)
        {
            if (frameInfo.Type != HikvisionPlayCtrlNative.FrameTypeYv12
                || frameInfo.Width <= 0
                || frameInfo.Height <= 0)
            {
                return;
            }

            UpdateAspectFitRenderBounds(frameInfo.Width, frameInfo.Height);

            var expectedSize = frameInfo.Width * frameInfo.Height * 3 / 2;
            if (buffer == IntPtr.Zero || size < expectedSize)
            {
                return;
            }

            var frameClockTicks = Stopwatch.GetTimestamp();
            var frameUtc = DateTime.UtcNow;
            var nowTicks = frameUtc.Ticks;
            var previousTicks = Interlocked.Read(ref _lastSampleTicks);
            if (nowTicks - previousTicks < SampleIntervalTicks
                || Interlocked.CompareExchange(ref _lastSampleTicks, nowTicks, previousTicks) != previousTicks)
            {
                return;
            }

            var frameData = new byte[expectedSize];
            Marshal.Copy(buffer, frameData, 0, expectedSize);
            lock (_latestFrameSync)
            {
                _latestDecodedFrame = frameData;
                _latestFrameCapturedAtUtc = frameUtc;
                _latestStreamTimestampMs = frameInfo.Timestamp;
                _latestStreamFrameNumber = frameInfo.FrameNumber;
                _latestFrameClockTicks = frameClockTicks;
                LastFrameWidth = frameInfo.Width;
                LastFrameHeight = frameInfo.Height;
            }
            var handler = FrameSampled;
            if (handler != null)
            {
                handler(
                    this,
                    new DecodedVideoFrameEventArgs(
                        frameData,
                        frameInfo.Width,
                        frameInfo.Height,
                        DateTime.UtcNow, frameInfo.Timestamp, frameInfo.FrameNumber, frameClockTicks, _streamSessionId)
                    {
                        ReplayCapture = Volatile.Read(ref _replayCapture)
                    });
            }
        }

        /// <summary>
        /// 在PlayCtrl显示帧的设备上下文中绘制最新AIDT目标框和置信度。
        /// </summary>
        private void DrawDetectionOverlay(int port, IntPtr deviceContext, int userData)
        {
            if (deviceContext == IntPtr.Zero || _renderWindowHandle == IntPtr.Zero)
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

            NativeRect clientRect;
            if ((detections.Count == 0 && holeOverlays.Count == 0 && !gunTip.HasValue)
                || sourceWidth <= 0
                || sourceHeight <= 0
                || !GetClientRect(_renderWindowHandle, out clientRect))
            {
                return;
            }

            var destinationWidth = Math.Max(1, clientRect.Right - clientRect.Left);
            var destinationHeight = Math.Max(1, clientRect.Bottom - clientRect.Top);
            var scaleX = (float)destinationWidth / sourceWidth;
            var scaleY = (float)destinationHeight / sourceHeight;

            using (var graphics = Graphics.FromHdc(deviceContext))
            using (var pen = new Pen(Color.Lime, 3F))
            using (var font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold))
            using (var textBrush = new SolidBrush(Color.Black))
            using (var labelBrush = new SolidBrush(Color.Lime))
            using (var crossPen = new Pen(Color.OrangeRed, 3F))
            {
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

        /// <summary>
        /// 在PictureBox内部创建独立播放子窗口，用于承载完整等比缩放的视频画面。
        /// </summary>
        private void CreateRenderWindow()
        {
            DestroyRenderWindow();
            NativeRect clientRect;
            if (!GetClientRect(_playWindowHandle, out clientRect))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "读取视频窗口尺寸失败。");
            }

            var width = Math.Max(1, clientRect.Right - clientRect.Left);
            var height = Math.Max(1, clientRect.Bottom - clientRect.Top);
            _renderWindowHandle = CreateWindowEx(
                0,
                "STATIC",
                string.Empty,
                WindowStyleChild | WindowStyleVisible | StaticStyleBlackRectangle,
                0,
                0,
                width,
                height,
                _playWindowHandle,
                IntPtr.Zero,
                IntPtr.Zero,
                IntPtr.Zero);
            if (_renderWindowHandle == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "创建视频渲染子窗口失败。");
            }

            _renderX = 0;
            _renderY = 0;
            _renderWidth = width;
            _renderHeight = height;
        }

        /// <summary>
        /// 按Aspect Fit计算等比播放区域，完整显示视频并将必要的黑边均匀留在两侧或上下。
        /// </summary>
        private void UpdateAspectFitRenderBounds(int sourceWidth, int sourceHeight)
        {
            var renderWindow = _renderWindowHandle;
            var playWindow = _playWindowHandle;
            if (renderWindow == IntPtr.Zero || playWindow == IntPtr.Zero || sourceWidth <= 0 || sourceHeight <= 0)
            {
                return;
            }

            NativeRect clientRect;
            if (!GetClientRect(playWindow, out clientRect))
            {
                return;
            }

            var clientWidth = Math.Max(1, clientRect.Right - clientRect.Left);
            var clientHeight = Math.Max(1, clientRect.Bottom - clientRect.Top);
            var scale = Math.Min((double)clientWidth / sourceWidth, (double)clientHeight / sourceHeight);
            var width = Math.Max(1, (int)Math.Floor(sourceWidth * scale));
            var height = Math.Max(1, (int)Math.Floor(sourceHeight * scale));
            var x = (clientWidth - width) / 2;
            var y = (clientHeight - height) / 2;
            if (x == _renderX && y == _renderY && width == _renderWidth && height == _renderHeight)
            {
                return;
            }

            if (SetWindowPos(
                    renderWindow,
                    IntPtr.Zero,
                    x,
                    y,
                    width,
                    height,
                    SetWindowPositionNoActivate | SetWindowPositionNoZOrder | SetWindowPositionShowWindow))
            {
                _renderX = x;
                _renderY = y;
                _renderWidth = width;
                _renderHeight = height;
            }
        }

        /// <summary>
        /// 销毁当前播放子窗口并清除上一次Aspect Fit布局缓存。
        /// </summary>
        private void DestroyRenderWindow()
        {
            if (_renderWindowHandle != IntPtr.Zero)
            {
                DestroyWindow(_renderWindowHandle);
                _renderWindowHandle = IntPtr.Zero;
            }
            _renderX = int.MinValue;
            _renderY = int.MinValue;
            _renderWidth = 0;
            _renderHeight = 0;
        }

        /// <summary>
        /// 停止、关闭并释放当前PlayCtrl端口；调用方必须持有player锁。
        /// </summary>
        private void CleanupPlayerCore()
        {
            if (_playPort < 0)
            {
                return;
            }

            var port = _playPort;
            _playPort = -1;
            HikvisionPlayCtrlNative.PlayM4_Stop(port);
            HikvisionPlayCtrlNative.PlayM4_CloseStream(port);
            HikvisionPlayCtrlNative.PlayM4_FreePort(port);
        }

        /// <summary>
        /// 停止录像的公共实现；资源清理阶段可选择忽略 SDK 失败以继续释放相机句柄。
        /// </summary>
        private string StopRecordingCore(bool throwOnFailure)
        {
            if (!IsRecording)
            {
                return string.Empty;
            }

            var filePath = _recordingFilePath;
            _recordingFilePath = string.Empty;
            var replayCapture = Interlocked.Exchange(ref _replayCapture, null);
            var succeeded = _realHandle >= 0 && HikvisionNetSdkNative.NET_DVR_StopSaveRealData(_realHandle);
            if (replayCapture != null)
            {
                ReplayFileCoordinator.TrackClose(filePath, replayCapture.StopAsync(succeeded), replayCapture.Warning);
            }
            if (!succeeded && throwOnFailure)
            {
                throw CreateSdkException("停止并封装录像失败");
            }

            return filePath;
        }

        /// <summary>
        /// 检查实时预览句柄，防止在相机尚未连接时调用抓拍或录像接口。
        /// </summary>
        private void EnsurePreviewIsRunning()
        {
            if (_realHandle < 0)
            {
                throw new InvalidOperationException("相机尚未开始实时预览。");
            }
        }

        /// <summary>
        /// 校验输出文件名并创建所属目录，确保原生 SDK 可以直接写入文件。
        /// </summary>
        private static void EnsureOutputDirectory(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("输出文件路径不能为空。", "filePath");
            }

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        /// <summary>
        /// 将 PlayCtrl 输出的 YV12 帧转换为 24 位 BGR 位图，供按需抓拍保存。
        /// </summary>
        private static Bitmap ConvertYv12ToBitmap(byte[] yv12, int width, int height)
        {
            var expectedSize = width * height * 3 / 2;
            if (yv12 == null || width <= 0 || height <= 0 || yv12.Length < expectedSize)
            {
                throw new ArgumentException("YV12 图像数据或尺寸无效。", "yv12");
            }

            var bitmap = new Bitmap(width, height, PixelFormat.Format24bppRgb);
            var rectangle = new Rectangle(0, 0, width, height);
            var bitmapData = bitmap.LockBits(rectangle, ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            try
            {
                var yPlaneSize = width * height;
                var chromaWidth = width / 2;
                var vPlaneOffset = yPlaneSize;
                var uPlaneOffset = yPlaneSize + yPlaneSize / 4;
                var row = new byte[width * 3];
                for (var y = 0; y < height; y++)
                {
                    for (var x = 0; x < width; x++)
                    {
                        var yValue = yv12[y * width + x] - 16;
                        var chromaIndex = (y / 2) * chromaWidth + x / 2;
                        var vValue = yv12[vPlaneOffset + chromaIndex] - 128;
                        var uValue = yv12[uPlaneOffset + chromaIndex] - 128;
                        var luminance = Math.Max(0, yValue);
                        var red = ClampColor((298 * luminance + 409 * vValue + 128) >> 8);
                        var green = ClampColor((298 * luminance - 100 * uValue - 208 * vValue + 128) >> 8);
                        var blue = ClampColor((298 * luminance + 516 * uValue + 128) >> 8);
                        var pixelOffset = x * 3;
                        row[pixelOffset] = blue;
                        row[pixelOffset + 1] = green;
                        row[pixelOffset + 2] = red;
                    }

                    var destination = bitmapData.Stride >= 0
                        ? IntPtr.Add(bitmapData.Scan0, y * bitmapData.Stride)
                        : IntPtr.Add(bitmapData.Scan0, (height - 1 - y) * -bitmapData.Stride);
                    Marshal.Copy(row, 0, destination, row.Length);
                }
            }
            catch
            {
                bitmap.UnlockBits(bitmapData);
                bitmap.Dispose();
                throw;
            }

            bitmap.UnlockBits(bitmapData);
            return bitmap;
        }

        /// <summary>
        /// 将 YUV 转换结果限制到 8 位颜色通道范围。
        /// </summary>
        private static byte ClampColor(int value)
        {
            return (byte)Math.Max(0, Math.Min(255, value));
        }

        /// <summary>
        /// 检查PlayCtrl调用结果，并附带播放端口错误码。
        /// </summary>
        private void EnsurePlayerCall(bool succeeded, string operation)
        {
            if (!succeeded)
            {
                throw new InvalidOperationException(
                    string.Format(
                        "PlayCtrl{0}失败，错误码：{1}。",
                        operation,
                        HikvisionPlayCtrlNative.PlayM4_GetLastError(_playPort)));
            }
        }

        /// <summary>
        /// 首次使用时初始化SDK，并设置登录超时与断线自动重连。
        /// </summary>
        private void EnsureSdkInitialized()
        {
            if (_sdkInitialized)
            {
                return;
            }

            lock (SdkSync)
            {
                if (_sdkReferenceCount == 0)
                {
                    if (!HikvisionNetSdkNative.NET_DVR_Init())
                    {
                        throw CreateSdkException("初始化HCNetSDK失败");
                    }

                    HikvisionNetSdkNative.NET_DVR_SetConnectTime(3000, 1);
                    HikvisionNetSdkNative.NET_DVR_SetReconnect(10000, 1);
                }

                _sdkReferenceCount++;
                _sdkInitialized = true;
            }
        }

        /// <summary>
        /// 释放当前服务持有的HCNetSDK引用，仅在最后一个相机服务退出时清理全局SDK。
        /// </summary>
        private void ReleaseSdk()
        {
            lock (SdkSync)
            {
                if (!_sdkInitialized)
                {
                    return;
                }

                _sdkInitialized = false;
                _sdkReferenceCount = Math.Max(0, _sdkReferenceCount - 1);
                if (_sdkReferenceCount == 0)
                {
                    HikvisionNetSdkNative.NET_DVR_Cleanup();
                }
            }
        }

        /// <summary>
        /// 创建带有正确固定数组长度的设备信息接收结构。
        /// </summary>
        private static HikvisionNetSdkNative.DeviceInfoV30 CreateDeviceInfo()
        {
            return new HikvisionNetSdkNative.DeviceInfoV30
            {
                SerialNumber = new byte[HikvisionNetSdkNative.SerialNumberLength],
                Reserved = new byte[9]
            };
        }

        /// <summary>
        /// 创建低缓冲TCP取流参数；窗口渲染交给PlayCtrl，避免SDK重复播放。
        /// </summary>
        private static HikvisionNetSdkNative.PreviewInfo CreatePreviewInfo(HikCameraParameterInfo configuration)
        {
            return new HikvisionNetSdkNative.PreviewInfo
            {
                Channel = configuration.Channel,
                StreamType = (uint)configuration.StreamType,
                LinkMode = 0,
                PlayWindow = IntPtr.Zero,
                Blocked = false,
                PassbackRecord = false,
                PreviewMode = 0,
                StreamId = new byte[HikvisionNetSdkNative.StreamIdLength],
                ProtocolType = 0,
                DisplayBufferCount = 1,
                Reserved = new byte[215]
            };
        }

        /// <summary>
        /// 校验网络预览必需配置，避免把无效数据传入原生SDK。
        /// </summary>
        private static void ValidateConfiguration(HikCameraParameterInfo configuration, IntPtr playWindowHandle)
        {
            ValidateDeviceConfiguration(configuration);

            if (configuration.Channel <= 0 || !Enum.IsDefined(typeof(HikStreamType), configuration.StreamType))
            {
                throw new InvalidOperationException("相机通道必须大于0，码流类型必须在0到3之间。");
            }

            if (playWindowHandle == IntPtr.Zero)
            {
                throw new InvalidOperationException("视频显示窗口尚未创建。");
            }
        }

        /// <summary>
        /// 校验设备登录所需的网络参数，不依赖尚未创建的预览窗口。
        /// </summary>
        private static void ValidateDeviceConfiguration(HikCameraParameterInfo configuration)
        {
            if (configuration == null)
            {
                throw new ArgumentNullException("configuration");
            }
            if (string.IsNullOrWhiteSpace(configuration.DeviceAddress))
            {
                throw new InvalidOperationException("请先在参数配置中填写相机设备地址。");
            }
            if (configuration.DevicePort == 0 || string.IsNullOrWhiteSpace(configuration.UserName))
            {
                throw new InvalidOperationException("相机SDK端口和用户名不能为空。");
            }
        }

        /// <summary>
        /// 判断现有登录会话是否仍对应相同设备和账号，避免重复登录。
        /// </summary>
        private bool IsSameConnectedDevice(HikCameraParameterInfo configuration)
        {
            return _connectedConfiguration != null
                   && string.Equals(_connectedConfiguration.DeviceAddress, configuration.DeviceAddress, StringComparison.OrdinalIgnoreCase)
                   && _connectedConfiguration.DevicePort == configuration.DevicePort
                   && string.Equals(_connectedConfiguration.UserName, configuration.UserName, StringComparison.Ordinal)
                   && string.Equals(_connectedConfiguration.Password, configuration.Password, StringComparison.Ordinal);
        }

        /// <summary>
        /// 将SDK最近一次错误码包装成可直接显示和记录的异常。
        /// </summary>
        private static InvalidOperationException CreateSdkException(string operation)
        {
            return new InvalidOperationException(
                string.Format("{0}，HCNetSDK错误码：{1}。", operation, HikvisionNetSdkNative.NET_DVR_GetLastError()));
        }

        /// <summary>
        /// 防止释放后再次访问原生SDK资源。
        /// </summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            internal int Left;
            internal int Top;
            internal int Right;
            internal int Bottom;
        }

        private const uint WindowStyleChild = 0x40000000;
        private const uint WindowStyleVisible = 0x10000000;
        private const uint StaticStyleBlackRectangle = 0x00000004;
        private const uint SetWindowPositionNoZOrder = 0x0004;
        private const uint SetWindowPositionNoActivate = 0x0010;
        private const uint SetWindowPositionShowWindow = 0x0040;

        /// <summary>创建承载PlayCtrl画面的原生子窗口。</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(
            uint extendedStyle,
            string className,
            string windowName,
            uint style,
            int x,
            int y,
            int width,
            int height,
            IntPtr parentWindow,
            IntPtr menu,
            IntPtr instance,
            IntPtr parameter);

        /// <summary>调整原生渲染子窗口的居中裁剪区域。</summary>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(
            IntPtr windowHandle,
            IntPtr insertAfter,
            int x,
            int y,
            int width,
            int height,
            uint flags);

        /// <summary>销毁不再使用的原生渲染子窗口。</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyWindow(IntPtr windowHandle);

        /// <summary>获取视频窗口客户区尺寸供检测框坐标缩放。</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr windowHandle, out NativeRect rectangle);
    }
}
