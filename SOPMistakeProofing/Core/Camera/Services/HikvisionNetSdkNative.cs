using System;
using System.Runtime.InteropServices;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 提供实时预览所需的最小 HCNetSDK 原生接口定义。
    /// </summary>
    internal static class HikvisionNetSdkNative
    {
        internal const int DeviceAddressMaxLength = 129;
        internal const int LoginUserNameMaxLength = 64;
        internal const int LoginPasswordMaxLength = 64;
        internal const int SerialNumberLength = 48;
        internal const int StreamIdLength = 32;

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void LoginResultCallback(int userId, int result, IntPtr deviceInfo, IntPtr userData);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void RealDataCallback(
            int realHandle,
            uint dataType,
            IntPtr buffer,
            uint bufferSize,
            IntPtr userData);

        [StructLayout(LayoutKind.Sequential)]
        internal struct UserLoginInfo
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = DeviceAddressMaxLength, ArraySubType = UnmanagedType.I1)]
            internal byte[] DeviceAddress;
            internal byte UseTransport;
            internal ushort Port;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = LoginUserNameMaxLength, ArraySubType = UnmanagedType.I1)]
            internal byte[] UserName;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = LoginPasswordMaxLength, ArraySubType = UnmanagedType.I1)]
            internal byte[] Password;
            internal LoginResultCallback LoginResult;
            internal IntPtr UserData;
            [MarshalAs(UnmanagedType.Bool)]
            internal bool UseAsyncLogin;
            internal byte ProxyType;
            internal byte UseUtcTime;
            internal byte LoginMode;
            internal byte UseHttps;
            internal int ProxyId;
            internal byte VerifyMode;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 119, ArraySubType = UnmanagedType.I1)]
            internal byte[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct DeviceInfoV30
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = SerialNumberLength, ArraySubType = UnmanagedType.I1)]
            internal byte[] SerialNumber;
            internal byte AlarmInputPortCount;
            internal byte AlarmOutputPortCount;
            internal byte DiskCount;
            internal byte DeviceType;
            internal byte AnalogChannelCount;
            internal byte StartChannel;
            internal byte AudioChannelCount;
            internal byte IpChannelCount;
            internal byte ZeroChannelCount;
            internal byte MainProtocol;
            internal byte SubProtocol;
            internal byte Support;
            internal byte Support1;
            internal byte Support2;
            internal ushort DeviceModel;
            internal byte Support3;
            internal byte MultiStreamProtocol;
            internal byte StartDigitalChannel;
            internal byte StartTalkChannel;
            internal byte HighDigitalChannelCount;
            internal byte Support4;
            internal byte LanguageType;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 9, ArraySubType = UnmanagedType.I1)]
            internal byte[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct DeviceInfoV40
        {
            internal DeviceInfoV30 DeviceInfo;
            internal byte SupportLock;
            internal byte RetryLoginTime;
            internal byte PasswordLevel;
            internal byte ProxyType;
            internal uint RemainingLockTime;
            internal byte CharacterEncoding;
            internal byte SupportDeviceV5;
            internal byte Support;
            internal byte LoginMode;
            internal int OemCode;
            internal int RemainingPasswordValidity;
            internal byte PasswordValidityEnabled;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 243, ArraySubType = UnmanagedType.I1)]
            internal byte[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PreviewInfo
        {
            internal int Channel;
            internal uint StreamType;
            internal uint LinkMode;
            internal IntPtr PlayWindow;
            [MarshalAs(UnmanagedType.Bool)]
            internal bool Blocked;
            [MarshalAs(UnmanagedType.Bool)]
            internal bool PassbackRecord;
            internal byte PreviewMode;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = StreamIdLength, ArraySubType = UnmanagedType.I1)]
            internal byte[] StreamId;
            internal byte ProtocolType;
            internal byte Reserved1;
            internal byte VideoCodingType;
            internal uint DisplayBufferCount;
            internal byte NpqMode;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 215, ArraySubType = UnmanagedType.I1)]
            internal byte[] Reserved;
        }

        /// <summary>初始化 HCNetSDK 全局资源。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_Init();

        /// <summary>释放 HCNetSDK 全局资源。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_Cleanup();

        /// <summary>设置设备连接超时和重试次数。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_SetConnectTime(uint waitTime, uint tryTimes);

        /// <summary>设置断线重连间隔及启用状态。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_SetReconnect(uint interval, int enableReconnect);

        /// <summary>使用 V40 登录参数同步登录设备。</summary>
        [DllImport("HCNetSDK.dll")]
        internal static extern int NET_DVR_Login_V40(ref UserLoginInfo loginInfo, ref DeviceInfoV40 deviceInfo);

        /// <summary>使用ANSI字符串参数同步登录设备，兼容.NET 8字符串封送。</summary>
        [DllImport("HCNetSDK.dll", CharSet = CharSet.Ansi)]
        internal static extern int NET_DVR_Login_V30(
            string deviceAddress,
            int port,
            string userName,
            string password,
            ref DeviceInfoV30 deviceInfo);

        /// <summary>注销设备登录会话。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_Logout(int userId);

        /// <summary>启动实时预览并由 SDK 直接渲染到窗口。</summary>
        [DllImport("HCNetSDK.dll")]
        internal static extern int NET_DVR_RealPlay_V40(
            int userId,
            ref PreviewInfo previewInfo,
            RealDataCallback realDataCallback,
            IntPtr userData);

        /// <summary>停止指定实时预览句柄。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_StopRealPlay(int realHandle);

        /// <summary>请求设备立即产生指定通道的关键帧，便于录像文件从完整画面开始。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_MakeKeyFrame(int userId, int channel);

        /// <summary>按指定封装格式把实时预览码流保存到本地文件。</summary>
        [DllImport("HCNetSDK.dll", CharSet = CharSet.Ansi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_SaveRealData_V30(int realHandle, uint streamType, string fileName);

        /// <summary>停止保存实时码流并完成录像文件封装。</summary>
        [DllImport("HCNetSDK.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool NET_DVR_StopSaveRealData(int realHandle);

        /// <summary>获取当前线程最近一次 SDK 错误码。</summary>
        [DllImport("HCNetSDK.dll")]
        internal static extern uint NET_DVR_GetLastError();
    }
}
