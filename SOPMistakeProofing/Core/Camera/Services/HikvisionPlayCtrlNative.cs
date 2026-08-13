using System;
using System.Runtime.InteropServices;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 提供海康 PlayCtrl 实时码流解码、窗口播放和叠加绘图所需的最小原生接口。
    /// </summary>
    internal static class HikvisionPlayCtrlNative
    {
        internal const uint StreamRealtime = 0;
        internal const int FrameTypeYv12 = 3;

        [StructLayout(LayoutKind.Sequential)]
        internal struct FrameInfo
        {
            internal int Width;
            internal int Height;
            internal int Timestamp;
            internal int Type;
            internal int FrameRate;
            internal uint FrameNumber;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void DecodeCallback(
            int port,
            IntPtr buffer,
            int size,
            ref FrameInfo frameInfo,
            int reserved1,
            int reserved2);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void DrawCallback(int port, IntPtr deviceContext, int userData);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        internal delegate void FileEndCallback(int port, IntPtr userData);

        /// <summary>申请一个播放端口。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_GetPort(ref int port);

        /// <summary>释放指定播放端口。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_FreePort(int port);

        /// <summary>将播放端口设置为实时码流模式。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_SetStreamOpenMode(int port, uint mode);

        /// <summary>使用系统头打开实时码流解码器。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_OpenStream(int port, IntPtr headerBuffer, uint headerSize, uint bufferPoolSize);

        /// <summary>打开本地录像文件并准备解码播放。</summary>
        [DllImport("PlayCtrl.dll", CharSet = CharSet.Ansi, CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_OpenFile(int port, string fileName);

        /// <summary>向播放端口输入压缩码流数据。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_InputData(int port, IntPtr buffer, uint size);

        /// <summary>注册解码后原始视频帧回调。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_SetDecCallBackEx(
            int port,
            DecodeCallback callback,
            IntPtr destinationBuffer,
            int destinationBufferSize);

        /// <summary>注册视频显示阶段的检测框绘图回调。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_RegisterDrawFun(int port, DrawCallback callback, int userData);

        /// <summary>注册本地录像播放结束回调。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_SetFileEndCallback(int port, FileEndCallback callback, IntPtr userData);

        /// <summary>开始解码并把视频渲染到指定窗口。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_Play(int port, IntPtr playWindow);

        /// <summary>停止指定播放端口。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_Stop(int port);

        /// <summary>关闭指定端口的实时码流。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_CloseStream(int port);

        /// <summary>关闭指定端口已经打开的本地录像文件。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_CloseFile(int port);

        /// <summary>设置播放显示缓冲帧数以控制预览延迟。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool PlayM4_SetDisplayBuf(int port, uint frameCount);

        /// <summary>获取指定播放端口最近一次错误码。</summary>
        [DllImport("PlayCtrl.dll", CallingConvention = CallingConvention.StdCall)]
        internal static extern uint PlayM4_GetLastError(int port);
    }
}
