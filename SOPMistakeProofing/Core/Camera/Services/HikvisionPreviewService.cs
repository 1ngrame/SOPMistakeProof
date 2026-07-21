using System;
using System.Text;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 管理海康网络摄像机登录和 HCNetSDK 窗口实时预览生命周期。
    /// </summary>
    public sealed class HikvisionPreviewService : IDisposable
    {
        private int _userId = -1;
        private int _realHandle = -1;
        private bool _sdkInitialized;
        private bool _disposed;

        public bool IsPreviewing { get { return _realHandle >= 0; } }

        /// <summary>
        /// 初始化 SDK、登录设备并将实时码流直接显示到指定窗口句柄。
        /// </summary>
        public void StartPreview(HikCameraParameterInfo configuration, IntPtr playWindowHandle)
        {
            ThrowIfDisposed();
            ValidateConfiguration(configuration, playWindowHandle);
            StopPreview();
            EnsureSdkInitialized();

            var loginInfo = CreateLoginInfo(configuration);
            var deviceInfo = CreateDeviceInfo();
            _userId = HikvisionNetSdkNative.NET_DVR_Login_V40(ref loginInfo, ref deviceInfo);
            if (_userId < 0)
            {
                throw CreateSdkException("登录相机失败");
            }

            var previewInfo = CreatePreviewInfo(configuration, playWindowHandle);
            _realHandle = HikvisionNetSdkNative.NET_DVR_RealPlay_V40(
                _userId,
                ref previewInfo,
                IntPtr.Zero,
                IntPtr.Zero);
            if (_realHandle < 0)
            {
                var exception = CreateSdkException("启动实时预览失败");
                HikvisionNetSdkNative.NET_DVR_Logout(_userId);
                _userId = -1;
                throw exception;
            }
        }

        /// <summary>
        /// 停止实时预览并注销当前设备登录，SDK 保持初始化以便再次启动。
        /// </summary>
        public void StopPreview()
        {
            if (_realHandle >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_StopRealPlay(_realHandle);
                _realHandle = -1;
            }

            if (_userId >= 0)
            {
                HikvisionNetSdkNative.NET_DVR_Logout(_userId);
                _userId = -1;
            }
        }

        /// <summary>
        /// 释放预览、登录和 HCNetSDK 全局资源。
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

            _disposed = true;
        }

        /// <summary>
        /// 首次使用时初始化 SDK，并设置登录超时与断线自动重连。
        /// </summary>
        private void EnsureSdkInitialized()
        {
            if (_sdkInitialized)
            {
                return;
            }

            if (!HikvisionNetSdkNative.NET_DVR_Init())
            {
                throw CreateSdkException("初始化 HCNetSDK 失败");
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
        /// 创建低缓冲 TCP 预览参数，并把 SDK 渲染目标设为主界面视频窗口。
        /// </summary>
        private static HikvisionNetSdkNative.PreviewInfo CreatePreviewInfo(HikCameraParameterInfo configuration, IntPtr playWindowHandle)
        {
            return new HikvisionNetSdkNative.PreviewInfo
            {
                Channel = configuration.Channel,
                StreamType = (uint)configuration.StreamType,
                LinkMode = 0,
                PlayWindow = playWindowHandle,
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
        /// 校验网络预览必需配置，避免把无效数据传入原生 SDK。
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
                throw new InvalidOperationException("相机 SDK 端口和用户名不能为空。");
            }

            if (configuration.Channel <= 0 || !Enum.IsDefined(typeof(HikStreamType), configuration.StreamType))
            {
                throw new InvalidOperationException("相机通道必须大于 0，码流类型必须在 0 到 3 之间。");
            }

            if (playWindowHandle == IntPtr.Zero)
            {
                throw new InvalidOperationException("视频显示窗口尚未创建。");
            }
        }

        /// <summary>
        /// 把托管字符串复制到以零结尾的固定长度 ANSI 缓冲区。
        /// </summary>
        private static byte[] CopyText(string value, int bufferLength)
        {
            var buffer = new byte[bufferLength];
            var source = Encoding.Default.GetBytes(value ?? string.Empty);
            Buffer.BlockCopy(source, 0, buffer, 0, Math.Min(source.Length, bufferLength - 1));
            return buffer;
        }

        /// <summary>
        /// 将 SDK 最近一次错误码包装成可直接显示和记录的异常。
        /// </summary>
        private static InvalidOperationException CreateSdkException(string operation)
        {
            return new InvalidOperationException(string.Format("{0}，HCNetSDK 错误码：{1}。", operation, HikvisionNetSdkNative.NET_DVR_GetLastError()));
        }

        /// <summary>
        /// 防止释放后再次访问原生 SDK 资源。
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
