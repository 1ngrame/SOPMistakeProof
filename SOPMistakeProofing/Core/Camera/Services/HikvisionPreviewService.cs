using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 管理海康设备登录、PlayCtrl实时解码、窗口预览、抽帧和检测框绘制生命周期。
    /// </summary>
    public sealed class HikvisionPreviewService : IDisposable
    {
        private const uint NetDvrSystemHeader = 1;
        private const uint NetDvrStreamData = 2;
        private const long SampleIntervalTicks = TimeSpan.TicksPerMillisecond * 200;

        private readonly object _playerSync = new object();
        private readonly object _overlaySync = new object();
        private readonly ManualResetEventSlim _playerReady = new ManualResetEventSlim(false);
        private readonly HikvisionNetSdkNative.RealDataCallback _realDataCallback;
        private readonly HikvisionPlayCtrlNative.DecodeCallback _decodeCallback;
        private readonly HikvisionPlayCtrlNative.DrawCallback _drawCallback;
        private List<YoloDetectionBox> _overlayDetections = new List<YoloDetectionBox>();
        private int _overlaySourceWidth;
        private int _overlaySourceHeight;
        private int _userId = -1;
        private int _realHandle = -1;
        private int _playPort = -1;
        private long _lastSampleTicks;
        private IntPtr _playWindowHandle;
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

        /// <summary>
        /// 初始化SDK、登录设备、启动码流回调，并等待PlayCtrl成功渲染到目标窗口。
        /// </summary>
        public void StartPreview(HikCameraParameterInfo configuration, IntPtr playWindowHandle)
        {
            ThrowIfDisposed();
            ValidateConfiguration(configuration, playWindowHandle);
            StopPreview();
            EnsureSdkInitialized();

            _playWindowHandle = playWindowHandle;
            _playerStartupException = null;
            _playerReady.Reset();
            Interlocked.Exchange(ref _lastSampleTicks, 0);

            var loginInfo = CreateLoginInfo(configuration);
            var deviceInfo = CreateDeviceInfo();
            _userId = HikvisionNetSdkNative.NET_DVR_Login_V40(ref loginInfo, ref deviceInfo);
            if (_userId < 0)
            {
                throw CreateSdkException("登录相机失败");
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
                HikvisionNetSdkNative.NET_DVR_Logout(_userId);
                _userId = -1;
                throw exception;
            }

            if (!_playerReady.Wait(5000))
            {
                StopPreview();
                throw new InvalidOperationException("已连接相机，但5秒内未收到可解码视频系统头。");
            }

            if (_playerStartupException != null)
            {
                var exception = _playerStartupException;
                StopPreview();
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

        /// <summary>
        /// 清除所有检测框，防止停止检测后保留过期结果。
        /// </summary>
        public void ClearDetectionOverlay()
        {
            UpdateDetectionOverlay(null, 0, 0);
        }

        /// <summary>
        /// 停止码流、关闭PlayCtrl播放端口并注销设备登录。
        /// </summary>
        public void StopPreview()
        {
            if (_realHandle >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_StopRealPlay(_realHandle);
                _realHandle = -1;
            }

            lock (_playerSync)
            {
                CleanupPlayerCore();
            }

            if (_userId >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_Logout(_userId);
                _userId = -1;
            }

            _playWindowHandle = IntPtr.Zero;
            ClearDetectionOverlay();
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
                HikvisionNetSdkNative.NET_DVR_Cleanup();
                _sdkInitialized = false;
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
                        HikvisionPlayCtrlNative.PlayM4_Play(port, _playWindowHandle),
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
        /// 从YV12解码回调中每约200毫秒复制一帧，并立即通知后台推理层。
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

            var expectedSize = frameInfo.Width * frameInfo.Height * 3 / 2;
            if (buffer == IntPtr.Zero || size < expectedSize)
            {
                return;
            }

            var nowTicks = DateTime.UtcNow.Ticks;
            var previousTicks = Interlocked.Read(ref _lastSampleTicks);
            if (nowTicks - previousTicks < SampleIntervalTicks
                || Interlocked.CompareExchange(ref _lastSampleTicks, nowTicks, previousTicks) != previousTicks)
            {
                return;
            }

            var frameData = new byte[expectedSize];
            Marshal.Copy(buffer, frameData, 0, expectedSize);
            var handler = FrameSampled;
            if (handler != null)
            {
                handler(
                    this,
                    new DecodedVideoFrameEventArgs(
                        frameData,
                        frameInfo.Width,
                        frameInfo.Height,
                        DateTime.UtcNow));
            }
        }

        /// <summary>
        /// 在PlayCtrl显示帧的设备上下文中绘制最新person框和置信度。
        /// </summary>
        private void DrawDetectionOverlay(int port, IntPtr deviceContext, int userData)
        {
            if (deviceContext == IntPtr.Zero || _playWindowHandle == IntPtr.Zero)
            {
                return;
            }

            List<YoloDetectionBox> detections;
            int sourceWidth;
            int sourceHeight;
            lock (_overlaySync)
            {
                detections = new List<YoloDetectionBox>(_overlayDetections);
                sourceWidth = _overlaySourceWidth;
                sourceHeight = _overlaySourceHeight;
            }

            NativeRect clientRect;
            if (detections.Count == 0
                || sourceWidth <= 0
                || sourceHeight <= 0
                || !GetClientRect(_playWindowHandle, out clientRect))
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
            {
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
            }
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

            if (!HikvisionNetSdkNative.NET_DVR_Init())
            {
                throw CreateSdkException("初始化HCNetSDK失败");
            }

            _sdkInitialized = true;
            HikvisionNetSdkNative.NET_DVR_SetConnectTime(3000, 1);
            HikvisionNetSdkNative.NET_DVR_SetReconnect(10000, 1);
        }

        /// <summary>
        /// 根据项目配置构造同步登录参数和固定长度原生字符缓冲区。
        /// </summary>
        private static HikvisionNetSdkNative.UserLoginInfo CreateLoginInfo(HikCameraParameterInfo configuration)
        {
            return new HikvisionNetSdkNative.UserLoginInfo
            {
                DeviceAddress = CopyText(configuration.DeviceAddress, HikvisionNetSdkNative.DeviceAddressMaxLength),
                Port = configuration.DevicePort,
                UserName = CopyText(configuration.UserName, HikvisionNetSdkNative.LoginUserNameMaxLength),
                Password = CopyText(configuration.Password, HikvisionNetSdkNative.LoginPasswordMaxLength),
                UseAsyncLogin = false,
                LoginMode = 0,
                Reserved = new byte[119]
            };
        }

        /// <summary>
        /// 创建带有正确固定数组长度的设备信息接收结构。
        /// </summary>
        private static HikvisionNetSdkNative.DeviceInfoV40 CreateDeviceInfo()
        {
            return new HikvisionNetSdkNative.DeviceInfoV40
            {
                DeviceInfo = new HikvisionNetSdkNative.DeviceInfoV30
                {
                    SerialNumber = new byte[HikvisionNetSdkNative.SerialNumberLength],
                    Reserved = new byte[9]
                },
                Reserved = new byte[243]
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
        /// 把托管字符串复制到以零结尾的固定长度ANSI缓冲区。
        /// </summary>
        private static byte[] CopyText(string value, int bufferLength)
        {
            var buffer = new byte[bufferLength];
            var source = Encoding.Default.GetBytes(value ?? string.Empty);
            Buffer.BlockCopy(source, 0, buffer, 0, Math.Min(source.Length, bufferLength - 1));
            return buffer;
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

        /// <summary>获取视频窗口客户区尺寸供检测框坐标缩放。</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr windowHandle, out NativeRect rectangle);
    }
}
