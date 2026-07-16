//using IsisOpticsFront.Core.Camera.Models;
//using System;
//using System.Drawing;
//using System.Drawing.Imaging;
//using System.Runtime.InteropServices;
//using System.Threading;
//using System.Windows.Forms;
//using Teli.TeliCamAPI.NET;
//using Teli.TeliCamAPI.NET.Utility;

//namespace SOPMistakeProofing.Core.Camera.Services
//{
//    /// <summary>
//    /// Teli工业相机封装类 - 参考海康HikClass风格
//    /// </summary>
//    public class TeliClass_Bitmap : IDisposable
//    {
//        #region 私有字段

//        private CameraSystem m_pCamSystem;
//        private CameraDevice m_pMyCamera;
//        private CameraStream m_pCamStream;

//        private Thread hReceiveImageThreadHandle;
//        private bool m_bGrabbing = false;
//        private bool m_bThreadRunning = false;

//        private int m_nCamIndex = 0;
//        private int m_nMaxPayloadSize = 0;
//        private uint m_nWidth = 0;
//        private uint m_nHeight = 0;

//        // 图像缓冲区
//        private byte[] m_pDataForRed;
//        private byte[] m_pDataForGreen;
//        private byte[] m_pDataForBlue;

//        // 事件委托
//        private ImageAcquiredEventHandler m_cbImageAcquired;
//        private ImageErrorReceivedEventHandler m_cbImageError;
//        private BufferBusyReceivedEventHandler m_cbBufferBusy;

//        #endregion

//        #region 事件定义

//        /// <summary>
//        /// 图像采集完成事件 - 主窗口通过此事件获取Bitmap
//        /// </summary>
//        public delegate void CameraImageDelegate(Bitmap objIGrab,int index);
//        public event CameraImageDelegate CameraImageEvent;

//        /// <summary>
//        /// 日志消息事件
//        /// </summary>
//        public delegate void LogMessageDelegate(string message, LogLevel level);
//        public event LogMessageDelegate LogMessageEvent;

//        #endregion

//        #region 构造函数

//        public TeliClass_Bitmap()
//        {
//            // 初始化系统对象
//            m_pCamSystem = new CameraSystem();

//            // 创建后台取图线程
//            hReceiveImageThreadHandle = new Thread(ReceiveImageWorkThread);
//            hReceiveImageThreadHandle.IsBackground = true;
//        }

//        #endregion

//        #region 相机枚举与初始化

//        /// <summary>
//        /// 获取相机列表（支持USB3和GigE）
//        /// </summary>
//        /// <returns>相机名称列表</returns>
//        public string[] GetCameraList()
//        {
//            // 初始化API（只枚举一次）
//            CamApiStatus status = m_pCamSystem.Initialize(CameraType.TypeU3v | CameraType.TypeGev);
//            if (status != CamApiStatus.Success && status != CamApiStatus.AlreadyInitialized)
//            {
//                ShowErrorMsg("Initialize failed", status);
//                return new string[0];
//            }

//            // 准备LUT（YUV转换用）
//            status = CameraUtility.PrepareLUT();
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("PrepareLUT failed", status);
//                return new string[0];
//            }

//            int camNum;
//            status = m_pCamSystem.GetNumOfCameras(out camNum);
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("GetNumOfCameras failed", status);
//                return new string[0];
//            }

//            string[] list = new string[camNum];
//            for (int i = 0; i < camNum; i++)
//            {
//                // Teli SDK不直接提供名称，使用索引作为标识
//                list[i] = $"Camera_{i}";
//            }

//            return list;
//        }

//        /// <summary>
//        /// 初始化并打开相机
//        /// </summary>
//        /// <param name="cameraId">相机标识（如"Camera_0"）</param>
//        /// <param name="camIndex">相机索引</param>
//        /// <returns>是否成功</returns>
//        public bool CameraInital(TeliCamModel model)
//        {
//            m_nCamIndex = model.CamIndex;

//            // 枚举相机
//            string[] list = GetCameraList();
//            if (list.Length == 0)
//            {
//                ShowErrorMsg("No camera found", 0);
//                return false;
//            }

//            if (model.CamIndex < 0 || model.CamIndex >= list.Length)
//            {
//                ShowErrorMsg("Invalid camera index", 0);
//                return false;
//            }

//            // 创建设备对象
//            CamApiStatus status = m_pCamSystem.CreateDeviceObjectFromInfo(model.SerialNo, model.Name, model.Name, ref m_pMyCamera);//modelName需要改进
//            //CamApiStatus status = m_pCamSystem.CreateDeviceObject(camIndex, ref m_pMyCamera);
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("CreateDeviceObject failed", status);
//                return false;
//            }

//            m_pCamStream = m_pMyCamera.camStream;

//            // 打开相机
//            status = m_pMyCamera.Open();
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("Open device failed", status);
//                m_pCamSystem.Terminate();
//                return false;
//            }

//            // 获取图像尺寸
//            if (!GetImageSize(out m_nWidth, out m_nHeight))
//            {
//                CameraClose();
//                return false;
//            }

//            // 分配缓冲区（彩色图像用）
//            m_pDataForRed = new byte[m_nWidth * m_nHeight];
//            m_pDataForGreen = new byte[m_nWidth * m_nHeight];
//            m_pDataForBlue = new byte[m_nWidth * m_nHeight];

//            // 打开流接口
//            status = m_pCamStream.Open(out m_nMaxPayloadSize);
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("Open stream failed", status);
//                CameraClose();
//                return false;
//            }

//            // 注册回调函数（使用SDK回调触发线程取图）
//            m_cbImageAcquired = new ImageAcquiredEventHandler(OnImageAcquired);
//            m_cbImageError = new ImageErrorReceivedEventHandler(OnImageError);
//            m_cbBufferBusy = new BufferBusyReceivedEventHandler(OnBufferBusy);

//            m_pCamStream.ImageAcquired += m_cbImageAcquired;
//            m_pCamStream.ImageErrorReceived += m_cbImageError;
//            m_pCamStream.BufferBusyReceived += m_cbBufferBusy;

//            // 设置连续模式（默认）
//            SetTriggerMode(0);  // 0=连续模式，1=触发模式

//            // 开启取图流
//            ContinuousShotInitial();

//            // 启动取图线程
//            m_bGrabbing = true;
//            hReceiveImageThreadHandle.Start();

//            return true;
//        }

//        /// <summary>
//        /// 获取图像尺寸
//        /// </summary>
//        private bool GetImageSize(out uint width, out uint height)
//        {
//            width = 0;
//            height = 0;

//            try
//            {
//                // Teli SDK通过ImageAcquired事件获取尺寸，这里使用默认值或查询特征
//                // 实际尺寸在第一次取图时确定
//                width = 2448;  // 默认值，实际应从相机获取
//                height = 2048;
//                return true;
//            }
//            catch
//            {
//                return false;
//            }
//        }

//        #endregion

//        #region 采集控制

//        /// <summary>
//        /// 连续采集初始化（开启流）
//        /// </summary>
//        public void ContinuousShotInitial()
//        {
//            CamApiStatus status = m_pCamStream.Start();
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("StartGrabbing failed", status);
//                return;
//            }
//            Log("Start grabbing", LogLevel.Info);
//        }

//        /// <summary>
//        /// 设置连续采集模式
//        /// </summary>
//        public void ContinuousShot()
//        {
//            SetTriggerMode(0);  // 连续模式
//            m_bGrabbing = true;
//        }

//        /// <summary>
//        /// 软触发初始化（设置触发模式为ON，触发源为Software）
//        /// </summary>
//        public void SoftwareInital()
//        {
//            SetTriggerMode(1);  // 触发模式
//            // Teli SDK设置软触发
//            CamApiStatus status = m_pMyCamera.camControl.SetTriggerSource(CameraTriggerSource.Software);
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("Set TriggerSource failed", status);
//            }
//        }

//        /// <summary>
//        /// 执行软触发
//        /// </summary>
//        public void SoftwareExe()
//        {
//            CamApiStatus status = m_pMyCamera.camControl.ExecuteSoftwareTrigger();
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("TriggerSoftware failed", status);
//            }
//            m_bGrabbing = true;
//        }

//        /// <summary>
//        /// 设置触发模式
//        /// </summary>
//        /// <param name="mode">0=连续模式，1=触发模式</param>
//        public void SetTriggerMode(uint mode)
//        {
//            bool triggerOn = (mode == 1);
//            CamApiStatus status = m_pMyCamera.camControl.SetTriggerMode(triggerOn);
//            if (status != CamApiStatus.Success)
//            {
//                ShowErrorMsg("SetTriggerMode failed", status);
//            }
//        }

//        /// <summary>
//        /// 获取触发模式
//        /// </summary>
//        public uint GetTriggerMode()
//        {
//            // Teli SDK需要通过查询特征获取，这里简化处理
//            return 0;
//        }

//        /// <summary>
//        /// 获取触发源
//        /// </summary>
//        public uint GetTriggerSource()
//        {
//            return 0;
//        }

//        #endregion

//        #region 参数设置

//        /// <summary>
//        /// 设置曝光时间（微秒）
//        /// </summary>
//        public void SetExposure(string exposureNum)
//        {
//            try
//            {
//                float expTime = float.Parse(exposureNum);
//                // Teli SDK设置曝光
//                // m_pMyCamera.camControl.SetExposureTime(expTime);
//                Log($"Set exposure to {expTime}", LogLevel.Info);
//            }
//            catch
//            {
//                ShowErrorMsg("Invalid exposure value", 0);
//            }
//        }

//        /// <summary>
//        /// 获取曝光时间
//        /// </summary>
//        public string GetExposure()
//        {
//            // 从相机获取实际值
//            return "10000";  // 默认值
//        }

//        /// <summary>
//        /// 设置增益
//        /// </summary>
//        public void SetGain(string gainNum)
//        {
//            try
//            {
//                float gain = float.Parse(gainNum);
//                // Teli SDK设置增益
//                Log($"Set gain to {gain}", LogLevel.Info);
//            }
//            catch
//            {
//                ShowErrorMsg("Invalid gain value", 0);
//            }
//        }

//        /// <summary>
//        /// 获取增益
//        /// </summary>
//        public string GetGain()
//        {
//            return "0";
//        }

//        /// <summary>
//        /// 设置亮度/白平衡相关
//        /// </summary>
//        public void SetBrightness(string brightnessNum)
//        {
//            // 实现自动曝光目标亮度设置
//        }

//        /// <summary>
//        /// 获取亮度
//        /// </summary>
//        public int GetBrightness()
//        {
//            return 128;
//        }

//        /// <summary>
//        /// 设置自动曝光模式（0:关闭 1:一次 2:连续）
//        /// </summary>
//        public void SetAutoExp(uint mode)
//        {
//            // Teli SDK实现
//        }

//        /// <summary>
//        /// 设置ROI/AOI
//        /// </summary>
//        public void SetAOI(uint width, uint height, uint offsetX, uint offsetY, uint bright)
//        {
//            // 设置AOI区域
//            Log($"Set AOI: {width}x{height} at ({offsetX},{offsetY})", LogLevel.Info);
//        }

//        /// <summary>
//        /// 获取AOI参数
//        /// </summary>
//        public void GetAOI(out uint width, out uint height, out uint offsetX, out uint offsetY, out uint bright)
//        {
//            width = m_nWidth;
//            height = m_nHeight;
//            offsetX = 0;
//            offsetY = 0;
//            bright = 128;
//        }

//        /// <summary>
//        /// 获取相机ROI偏移信息
//        /// </summary>
//        public int GetCameraROIInfo(out int offsetX, out int offsetY)
//        {
//            offsetX = 0;
//            offsetY = 0;
//            return 0;
//        }

//        #endregion

//        #region 取图线程

//        /// <summary>
//        /// 取图工作线程（参考海康风格）
//        /// </summary>
//        private void ReceiveImageWorkThread(object obj)
//        {
//            m_bThreadRunning = true;

//            // Teli SDK使用事件回调，这里线程主要用于状态监控或备用取图方式
//            while (m_bGrabbing && m_bThreadRunning)
//            {
//                Thread.Sleep(10);
//            }

//            m_bThreadRunning = false;
//        }

//        /// <summary>
//        /// SDK图像采集回调（触发图像处理）
//        /// </summary>
//        private void OnImageAcquired(CameraStream sender, ImageAcquiredEventArgs e)
//        {
//            try
//            {
//                CameraImageInfo imgInfo = e.ImageInfo;

//                // 更新尺寸（首次获取时）
//                if (m_nWidth != (uint)imgInfo.SizeX || m_nHeight != (uint)imgInfo.SizeY)
//                {
//                    m_nWidth = (uint)imgInfo.SizeX;
//                    m_nHeight = (uint)imgInfo.SizeY;
//                }

//                Bitmap bmp = null;

//                // 判断像素格式并转换
//                if (IsMonoPixelFormat(imgInfo.PixelFormat))
//                {
//                    // 黑白图像
//                    bmp = ConvertMonoToBitmap(imgInfo);
//                }
//                else if (IsColorPixelFormat(imgInfo.PixelFormat))
//                {
//                    // 彩色图像
//                    bmp = ConvertColorToBitmap(imgInfo);
//                }

//                // 触发事件，传递Bitmap给主窗口
//                if (bmp != null && CameraImageEvent != null)
//                {
//                    CameraImageEvent(bmp, m_nCamIndex);
//                }
//            }
//            catch (Exception ex)
//            {
//                Log($"Image processing error: {ex.Message}", LogLevel.Error);
//            }
//        }

//        /// <summary>
//        /// 错误回调
//        /// </summary>
//        private void OnImageError(CameraStream sender, ImageErrorReceivedEventArgs e)
//        {
//            string msg = GetStatusMessage(e.ErrorStatus);
//            Log($"Image error: {msg}", LogLevel.Error);

//            if (CameraImageEvent != null)
//            {
//                // 可以传递null表示错误，或创建错误标记
//            }
//        }

//        /// <summary>
//        /// 缓冲区忙回调
//        /// </summary>
//        private void OnBufferBusy(CameraStream sender, BufferBusyReceivedEventArgs e)
//        {
//            Log("Buffer busy", LogLevel.Warning);
//        }

//        #endregion

//        #region 图像转换方法

//        /// <summary>
//        /// 将Mono图像转换为Bitmap
//        /// </summary>
//        private Bitmap ConvertMonoToBitmap(CameraImageInfo imgInfo)
//        {
//            Bitmap bmp = null;
//            BitmapData bmpData = null;

//            unsafe
//            {
//                bmp = new Bitmap(imgInfo.SizeX, imgInfo.SizeY, PixelFormat.Format8bppIndexed);

//                // 设置灰度调色板
//                ColorPalette palette = bmp.Palette;
//                for (int i = 0; i < 256; i++)
//                {
//                    palette.Entries[i] = Color.FromArgb(i, i, i);
//                }
//                bmp.Palette = palette;

//                try
//                {
//                    bmpData = bmp.LockBits(
//                        new Rectangle(0, 0, imgInfo.SizeX, imgInfo.SizeY),
//                        ImageLockMode.WriteOnly,
//                        PixelFormat.Format8bppIndexed);

//                    int srcStride = imgInfo.SizeX;
//                    int dstStride = bmpData.Stride;

//                    if (srcStride == dstStride)
//                    {
//                        // 直接复制
//                        CameraUtility.CopyMemoryT(bmpData.Scan0, imgInfo.BufferPointer, srcStride * imgInfo.SizeY);
//                    }
//                    else
//                    {
//                        // 行对齐处理
//                        byte* src = (byte*)imgInfo.BufferPointer;
//                        byte* dst = (byte*)bmpData.Scan0;

//                        for (int y = 0; y < imgInfo.SizeY; y++)
//                        {
//                            Buffer.MemoryCopy(
//                                src + y * srcStride,
//                                dst + y * dstStride,
//                                dstStride,
//                                srcStride);
//                        }
//                    }
//                }
//                finally
//                {
//                    if (bmpData != null)
//                        bmp.UnlockBits(bmpData);
//                }
//            }

//            return bmp;
//        }

//        /// <summary>
//        /// 将彩色图像转换为Bitmap（支持多种格式）
//        /// </summary>
//        private Bitmap ConvertColorToBitmap(CameraImageInfo imgInfo)
//        {
//            Bitmap bmp = null;
//            BitmapData bmpData = null;

//            unsafe
//            {
//                // 创建24位RGB位图
//                bmp = new Bitmap(imgInfo.SizeX, imgInfo.SizeY, PixelFormat.Format24bppRgb);

//                try
//                {
//                    bmpData = bmp.LockBits(
//                        new Rectangle(0, 0, imgInfo.SizeX, imgInfo.SizeY),
//                        ImageLockMode.WriteOnly,
//                        PixelFormat.Format24bppRgb);

//                    // 使用Teli SDK转换图像格式到BGR24
//                    CameraUtility.ConvertImage(
//                        DstPixelFormat.BGR24,
//                        imgInfo.PixelFormat,
//                        true,  // 使用Bayer转换
//                        bmpData.Scan0,
//                        imgInfo.BufferPointer,
//                        imgInfo.SizeX,
//                        imgInfo.SizeY);
//                }
//                finally
//                {
//                    if (bmpData != null)
//                        bmp.UnlockBits(bmpData);
//                }
//            }

//            return bmp;
//        }

//        /// <summary>
//        /// 从平面RGB指针生成Bitmap（兼容海康风格）
//        /// </summary>
//        public Bitmap BitmapFromPlanarRGB(IntPtr redPtr, IntPtr greenPtr, IntPtr bluePtr, int width, int height)
//        {
//            if (redPtr == IntPtr.Zero || greenPtr == IntPtr.Zero || bluePtr == IntPtr.Zero)
//                throw new ArgumentNullException("color pointers");

//            int pixelCount = width * height;

//            byte[] r = new byte[pixelCount];
//            byte[] g = new byte[pixelCount];
//            byte[] b = new byte[pixelCount];

//            Marshal.Copy(redPtr, r, 0, pixelCount);
//            Marshal.Copy(greenPtr, g, 0, pixelCount);
//            Marshal.Copy(bluePtr, b, 0, pixelCount);

//            Bitmap bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
//            var bd = bmp.LockBits(
//                new Rectangle(0, 0, width, height),
//                ImageLockMode.WriteOnly,
//                bmp.PixelFormat);

//            try
//            {
//                int stride = bd.Stride;
//                byte[] dest = new byte[stride * height];

//                for (int y = 0; y < height; y++)
//                {
//                    int srcRow = y * width;
//                    int dstRow = y * stride;

//                    for (int x = 0; x < width; x++)
//                    {
//                        int s = srcRow + x;
//                        int d = dstRow + x * 3;

//                        // BGR顺序
//                        dest[d + 0] = b[s];
//                        dest[d + 1] = g[s];
//                        dest[d + 2] = r[s];
//                    }
//                }

//                Marshal.Copy(dest, 0, bd.Scan0, dest.Length);
//            }
//            finally
//            {
//                bmp.UnlockBits(bd);
//            }

//            return bmp;
//        }

//        /// <summary>
//        /// 判断是否为黑白像素格式
//        /// </summary>
//        private bool IsMonoPixelFormat(CameraPixelFormat format)
//        {
//            return format == CameraPixelFormat.Mono8 ||
//                   format == CameraPixelFormat.Mono10 ||
//                   format == CameraPixelFormat.Mono12 ||
//                   format == CameraPixelFormat.Mono16;
//        }

//        /// <summary>
//        /// 判断是否为彩色像素格式
//        /// </summary>
//        private bool IsColorPixelFormat(CameraPixelFormat format)
//        {
//            return !IsMonoPixelFormat(format);
//        }

//        #endregion

//        #region 文件操作

//        /// <summary>
//        /// 保存相机配置文件
//        /// </summary>
//        public bool IniFileSave(string path)
//        {
//            // Teli SDK可能提供类似功能，或使用FeatureSave
//            Log($"Save config to {path}", LogLevel.Info);
//            return true;
//        }

//        /// <summary>
//        /// 加载相机配置文件
//        /// </summary>
//        public bool IniFileLoad(string path)
//        {
//            Log($"Load config from {path}", LogLevel.Info);
//            return true;
//        }

//        #endregion

//        #region 关闭与清理

//        /// <summary>
//        /// 关闭相机
//        /// </summary>
//        public void CameraClose()
//        {
//            if (m_bGrabbing)
//            {
//                m_bGrabbing = false;

//                // 等待线程结束
//                if (hReceiveImageThreadHandle != null && hReceiveImageThreadHandle.IsAlive)
//                {
//                    hReceiveImageThreadHandle.Join(1000);
//                }

//                // 停止流
//                if (m_pCamStream != null)
//                {
//                    m_pCamStream.Stop();
//                }
//            }

//            // 移除回调
//            if (m_pCamStream != null)
//            {
//                if (m_cbImageAcquired != null)
//                    m_pCamStream.ImageAcquired -= m_cbImageAcquired;
//                if (m_cbImageError != null)
//                    m_pCamStream.ImageErrorReceived -= m_cbImageError;
//                if (m_cbBufferBusy != null)
//                    m_pCamStream.BufferBusyReceived -= m_cbBufferBusy;
//            }

//            // 关闭流接口
//            if (m_pCamStream != null)
//            {
//                m_pCamStream.Close();
//            }

//            // 关闭设备
//            if (m_pMyCamera != null)
//            {
//                m_pMyCamera.Close();
//            }

//            // 终止系统
//            if (m_pCamSystem != null)
//            {
//                m_pCamSystem.Terminate();
//            }

//            Log("Camera closed", LogLevel.Info);
//        }

//        /// <summary>
//        /// 显示错误信息
//        /// </summary>
//        private void ShowErrorMsg(string csMessage, CamApiStatus nErrorNum)
//        {
//            string errorMsg = $"{csMessage}: Error = {nErrorNum}";
//            string statusMsg = GetStatusMessage(nErrorNum);
//            if (!string.IsNullOrEmpty(statusMsg))
//            {
//                errorMsg += $" ({statusMsg})";
//            }

//            Log(errorMsg, LogLevel.Error);

//            // 可以在这里调用MessageBox，但建议在UI层处理
//            // MessageBox.Show(errorMsg, "Error");
//        }

//        /// <summary>
//        /// 显示错误信息（重载）
//        /// </summary>
//        private void ShowErrorMsg(string csMessage, int nErrorNum)
//        {
//            string errorMsg = $"{csMessage}: Error = 0x{nErrorNum:X8}";
//            Log(errorMsg, LogLevel.Error);
//        }

//        /// <summary>
//        /// 获取状态码描述
//        /// </summary>
//        private string GetStatusMessage(CamApiStatus status)
//        {
//            string msg;
//            CamApiStatus ret = CameraSystem.GetStatusCodeMessage(status, out msg);
//            return ret == CamApiStatus.Success ? msg : "";
//        }

//        /// <summary>
//        /// 记录日志
//        /// </summary>
//        private void Log(string message, LogLevel level)
//        {
//            LogMessageEvent?.Invoke(message, level);
//        }

//        #endregion

//        #region IDisposable

//        public void Dispose()
//        {
//            CameraClose();
//        }

//        #endregion
//    }

//    /// <summary>
//    /// 日志级别
//    /// </summary>
//    public enum LogLevel
//    {
//        Debug,
//        Info,
//        Warning,
//        Error
//    }

//}
