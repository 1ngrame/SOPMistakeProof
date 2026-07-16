using SOPMistakeProofing.DAL;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using SOPMistakeProofing.Core.Algorithm.Models;

namespace SOPMistakeProofing.Core.Algorithm.Services
{ 
    public class NotchInspServices
    {
        private static readonly object _initLock = new object();
        public bool _isInitialized { get; set; }//模型是否初始化

        private const string DllName = "DL_Detect.dll";
        //private const string DllName = "E:\\Project\\NSS\\IsisOpticsFront\\IsisOpticsFront\\bin\\Debug\\DL_Notch\\DL_Detect\\dlls\\best";

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private static void EnsureDllLoaded()
        {
            //return;
            if (GetModuleHandle(DllName) != IntPtr.Zero)
                return;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates = new[]
            {
                Path.Combine(baseDir, DllName),
                Path.Combine(baseDir, "dlls", "best", DllName),
                Path.Combine(baseDir, "DL_Detect", "dlls", "best", DllName),
                Path.Combine(baseDir, "DL_Notch","DL_Detect", "dlls", "best", DllName)
            };

            foreach (var path in candidates)
            {
                if (!File.Exists(path))
                    continue;

                if (LoadLibrary(path) != IntPtr.Zero)
                    return;
            }

            // 兜底：交给系统按默认搜索路径加载（程序目录、PATH等）
            if (LoadLibrary(DllName) != IntPtr.Zero)
                return;

            throw new DllNotFoundException($"{DllName} not found. Place it in the application directory or one of: {string.Join("; ", candidates)}");
        }

        [DllImport(DllName)]
        static extern bool dl_init(); // 算法初始化

        [DllImport(DllName)]
        static extern IntPtr main_detect(string img_id, int cam_id, IntPtr imgbuffer, int img_height, int img_width, int img_stride, string standard); // 检测接口

        [DllImport(DllName)]
        static extern bool close_detect(); // 关闭检测线程

        public OperationResult NotchModelInit()
        {
            try
            {
                lock (_initLock)
                {
                    if (_isInitialized)
                        return new OperationResult(isSuccess: true, msg: "Notch算法已初始化");

                    EnsureDllLoaded();
                    bool ret = dl_init();
                    _isInitialized = ret;
                    return new OperationResult(isSuccess: ret, msg: ret ? "Notch算法初始化成功" : "Notch算法初始化失败");
                }
            }
            catch (Exception ee)
            {
                return new OperationResult(isSuccess: false, msg: $"Notch算法初始化异常，异常信息：{ee.Message}");
            }            
        }

        public OperationResult NotchModelDestroy()
        {
            try
            {
                lock (_initLock)
                {
                    if (!_isInitialized)
                        return new OperationResult(isSuccess: true, msg: "Notch算法未初始化，无需销毁");

                    EnsureDllLoaded();
                    var ret = close_detect();
                    if (ret)
                        _isInitialized = false;
                    return new OperationResult(isSuccess: ret, msg: ret ? "Notch算法销毁成功" : "Notch算法销毁失败");
                }
            }
            catch (Exception ee)
            {
                return new OperationResult(isSuccess: false, msg: $"Notch算法销毁异常，异常信息：{ee.Message}");
            }
            
        }

        public OperationResult NotchModelInspMethod(NotchInspInput model,out string json)
        {
            json = "";
            if (model == null || model.Bmp == null)
            {
                return new OperationResult(isSuccess: false, msg: "Notch图像为null");
            }

            if (!_isInitialized)
            {
                return new OperationResult(isSuccess: false, msg: "Notch算法未初始化，请先调用NotchModelInit");
            }

            if (model.Bmp.PixelFormat != PixelFormat.Format8bppIndexed)
            {
                return new OperationResult(isSuccess: false, msg: $"Notch图像像素格式必须为8bpp灰度，当前：{model.Bmp.PixelFormat}");
            }

            BitmapData imgData = null;
            try
            {
                EnsureDllLoaded();
                imgData = model.Bmp.LockBits(
                    new Rectangle(0, 0, model.Bmp.Width, model.Bmp.Height),
                    ImageLockMode.ReadOnly,
                    PixelFormat.Format8bppIndexed);
                // 控制参数
                string standard = "{\"CATS_STANDARD\":{\"ng\":[{\"desc\":\"置信度阈值\",\"value\":0.3},{\"desc\":\"检出灰度阈值上限\",\"value\":90},{\"desc\":\"检出灰度阈值下限\",\"value\":30},{\"desc\":\"浅类别灰度阈值\",\"value\":255},{\"desc\":\"面积卡控阈值\",\"value\":30}]}}";

                IntPtr strPtr = main_detect(model.ImageID ?? string.Empty, model.CamID, imgData.Scan0, imgData.Height, imgData.Width, imgData.Stride, standard);
                json = strPtr == IntPtr.Zero ? string.Empty : (Marshal.PtrToStringAnsi(strPtr) ?? string.Empty);
                return new OperationResult(isSuccess: true, msg: "Notch算法检测完成");
            }
            catch (Exception ee)
            {
                return new OperationResult(isSuccess:false,msg:$"Notch算法检测出错，{ee.Message}");
            }
            finally
            {
                try
                {
                    if (imgData != null)
                        model.Bmp.UnlockBits(imgData);
                }
                catch { }
            }
        }
    }
}
