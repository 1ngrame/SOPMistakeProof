//using System;
//using System.Collections.Generic;
//using System.Linq;
//using System.Runtime.InteropServices;
//using System.Text;
//using System.Threading.Tasks;
//using DALSA.SaperaLT.SapClassBasic;
//using SOPMistakeProofing.DAL;
//using IsisOpticsFront.Core.Camera.Models;

//namespace SOPMistakeProofing.Core.Camera.Services
//{
//    public class DalsaClass_JS
//    {
//        //对图像定义一个委托事件，为了主窗口提取Hobject
//        public delegate void CameraImageDelegate(IntPtr bitmap, int imgWidth, int imgHeight);
//        public event CameraImageDelegate CameraImageDalsaEvent;

//        //io输出信号事件，一般不用
//        public delegate short CameraIODel();
//        public event CameraIODel CameraIOEvent;

//        //帧开始信号事件
//        public delegate void StartFrameSigal();
//        public event StartFrameSigal StartFrameSigalEvent;

//        private SapLocation m_ServerLocation;                               // 设备的连接地址
//        private SapLocation m_AcqDeviceServerLocation;                      // 相机的连接地址
//        private SapAcqDevice m_AcqDevice;                                   // 采集设备----相机
//        private SapBuffer m_Buffers;                                        // 缓存对象
//        private SapTransfer m_Xfer;                                         // 传输对象
//        private SapAcquisition m_Acq;                                       // 采集控制.---采集卡
//        private SapGio m_IO;                                                // IO控制

//        DateTime dt_Start, dt_End;

//        /// <summary>
//        /// dalsa相机初始化
//        /// </summary>
//        /// <param name="ccfPath">ccf配置文件</param>
//        /// <param name="Card_SN">相机专家下，采集卡的显示名称</param>
//        /// <param name="Camera_SN">相机专家下，相机的显示名称</param>
//        /// <param name="ServerFlowIndex">插入多张卡，采集卡显示名称一样，需要用索引来区分采集卡位置</param>
//        /// <param name="deviceFlowIndex">连接多个相机，相机显示名称一样，需要用索引来区分相机位置</param>
//        /// <returns></returns>
//        public bool CardCameraInitial(DalsaModel dalsaModel)
//        {
//            if (dalsaModel.CardName.Trim().Length != 0)
//            {
//                m_ServerLocation = new SapLocation(dalsaModel.CardName, dalsaModel.CardFlowIndex);
//                m_Acq = new SapAcquisition(m_ServerLocation, dalsaModel.CcfPath);
//            }
//            if (dalsaModel.CameraName.Trim().Length != 0)
//            {
//                m_AcqDeviceServerLocation = new SapLocation(dalsaModel.CameraName, dalsaModel.CameraFlowIndex);
//                m_AcqDevice = new SapAcqDevice(m_AcqDeviceServerLocation, false);
//            }

//            m_Buffers = new SapBufferWithTrash(7, m_Acq, SapBuffer.MemoryType.ScatterGather);
//            m_Xfer = new SapAcqToBuf(m_Acq, m_Buffers);
//            m_IO = new SapGio(m_ServerLocation);

//            // Create acquisition object
//            if (!m_Acq.Create())
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }

//            if (!m_AcqDevice.Create())
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }

//            // End of frame event
//            m_Xfer.Pairs[0].EventType = SapXferPair.XferEventType.EndOfFrame;
//            m_Xfer.XferNotify += new SapXferNotifyHandler(m_Xfer_XferNotify);//结束帧信号，出图
//            m_Xfer.Pairs[0].Cycle = SapXferPair.CycleMode.NextWithTrash;
//            m_Acq.EnableEvent(SapAcquisition.AcqEventType.StartOfFrame);
//            m_Acq.AcqNotify += new SapAcqNotifyHandler(M_Acq_AcqNotify);//起始帧事件

//            if (m_Xfer.Pairs[0].Cycle != SapXferPair.CycleMode.NextWithTrash)
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }

//            if (m_Buffers.Create() == false)
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }
//            if (!m_Xfer.Create())
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }
//            if (!m_IO.Create())
//            {
//                DestroyObjects();
//                DisposeObjects();
//                return false;
//            }

//            return true;
//        }

//        private void M_Acq_AcqNotify(object sender, SapAcqNotifyEventArgs e)
//        {
//            dt_Start = DateTime.Now;
//            StartFrameSigalEvent?.Invoke();
//        }

//        void m_Xfer_XferNotify(object sender, SapXferNotifyEventArgs argsNotify)
//        {
//            try
//            {
//                if (argsNotify.Trash)
//                {
//                    return;
//                }
//                m_Buffers.GetAddress(out var addr);
//                CameraImageDalsaEvent(addr, m_Buffers.Height, m_Buffers.Width);
//                GC.Collect();
//            }
//            catch { }
//        }

//        public string GetExposure()
//        {
//            try
//            {
//                double ExPosureTime = 0;
//                if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                    m_AcqDevice.GetFeatureValue("ExposureTime", out ExPosureTime);
//                return ExPosureTime.ToString("F1");
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机获取曝光出错", ee);
//                return "-1";
//            }

//        }

//        public string GetGain()
//        {
//            try
//            {
//                double GainNum = 0;
//                if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                    m_AcqDevice.GetFeatureValue("Gain", out GainNum);
//                return GainNum.ToString("F1");
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机获取增益出错", ee);
//                return "-1";
//            }

//        }

//        /// <summary>
//        /// 获取内触发行频
//        /// </summary>
//        /// <returns></returns>
//        /// <exception cref="NotImplementedException"></exception>
//        public string GetInterLineRate(DalsaDeviceType type)
//        {
//            string linerate = "-1";
//            if (m_AcqDevice != null && m_AcqDevice.Initialized)
//            {
//                if (type == DalsaDeviceType.CameraLink)
//                {
//                    m_AcqDevice.GetFeatureValue("AcquisitionLineRate", out Int64 interLineRate);
//                    linerate = interLineRate.ToString();
//                }
//                else
//                {
//                    m_AcqDevice.GetFeatureValue("AcquisitionLineRate", out double interLineRate);
//                    linerate = interLineRate.ToString();
//                }
//            }
//            return linerate;
//        }

//        public bool GetIOState(IOType type, int num)
//        {
//            m_IO.set_PinConfig(num, SapGio.IOPinConfig.Output);
//            SapGio.IOPinState state = m_IO.get_PinState(num);
//            if (state == SapGio.IOPinState.High)
//            {
//                return true;
//            }
//            else
//            {
//                return false;
//            }
//        }

//        /// <summary>
//        /// 
//        /// </summary>
//        /// <param name="predivider">范围0-255</param>
//        /// <param name="multiplier">范围0-255</param>
//        public void SetEncoderDrop(string predivider = "1", string multiplier = "1")
//        {
//            m_Acq.SetParameter(SapAcquisition.Prm.SHAFT_ENCODER_DROP, int.Parse(predivider), true);
//            m_Acq.SetParameter(SapAcquisition.Prm.SHAFT_ENCODER_MULTIPLY, int.Parse(multiplier), true);
//        }

//        public void SetExpoure(string expoureNum)
//        {
//            if (!expoureNum.Trim().Equals(string.Empty))
//            {
//                try
//                {
//                    if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                        m_AcqDevice.SetFeatureValue("ExposureTime", Convert.ToDouble(expoureNum));
//                }
//                catch (Exception ee)
//                {
//                    LogHelper.Error("dalsa相机设置曝光出错", ee);
//                }

//            }
//        }

//        public void SetFrameMode(FrameTriggerMode objTriggerMode)
//        {
//            int prm = objTriggerMode == FrameTriggerMode.InterSoftTrigger ? 0 : 1;
//            try
//            {
//                m_Acq.SetParameter(SapAcquisition.Prm.EXT_FRAME_TRIGGER_ENABLE, prm, true);
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机设置帧触发模式出错", ee);
//            }
//        }

//        public void SetGain(string gainNum)
//        {
//            if (!gainNum.Trim().Equals(string.Empty))
//            {
//                try
//                {
//                    if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                    {
//                        m_AcqDevice.SetFeatureValue("Gain", Convert.ToDouble(gainNum));
//                    }
//                }
//                catch (Exception ee)
//                {
//                    LogHelper.Error("dalsa相机设置增益出错", ee);
//                }
//            }
//        }

//        public void SetInterLineRate(string value, DalsaDeviceType type)
//        {
//            if (!value.Trim().Equals(string.Empty))
//            {
//                try
//                {
//                    if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                    {
//                        if (type == DalsaDeviceType.CameraLink)
//                            m_AcqDevice.SetFeatureValue("AcquisitionLineRate", Int64.Parse(value));
//                        else
//                            m_AcqDevice.SetFeatureValue("AcquisitionLineRate", double.Parse(value));
//                    }
//                }
//                catch (Exception ee)
//                {
//                    LogHelper.Error("dalsa相机设置内触发行频出错", ee);
//                    return;
//                }

//            }
//        }

//        public void SetIOState(int pinNum, PinState state)
//        {
//            m_IO.set_PinConfig(pinNum, SapGio.IOPinConfig.Output);
//            if (state == PinState.High)
//            {
//                m_IO.set_PinState(pinNum, SapGio.IOPinState.High);
//            }
//            else
//            {
//                m_IO.set_PinState(pinNum, SapGio.IOPinState.Low);
//            }
//        }

//        /// <summary>
//        /// 设置行触发模式
//        /// </summary>
//        /// <param name="objMode"></param>
//        /// <returns></returns>
//        public bool SetLineTriggerMode(LineTriggerMode objMode)
//        {
//            try
//            {
//                if (objMode == LineTriggerMode.InterTrigger)
//                {
//                    m_Acq.SetParameter(SapAcquisition.Prm.LINE_TRIGGER_ENABLE, 1, true);
//                    return true;
//                }
//                else
//                {
//                    m_Acq.SetParameter(SapAcquisition.Prm.SHAFT_ENCODER_ENABLE, 1, true);
//                    return true;
//                }
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机设置行触发模式出错", ee);
//                return false;
//            }

//        }

//        public void SoftwareExe()
//        {
//            try
//            {
//                m_Buffers?.Clear();
//                m_Xfer.Snap();
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机软件触发出错", ee);
//            }
//        }

//        public bool StartGrab()
//        {
//            try
//            {
//                if (m_Xfer == null || !m_Xfer.Initialized) return false;
//                m_Buffers?.Clear();
//                return m_Xfer.Grab();
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机开始采集出错", ee);
//                return false;
//            }
//        }

//        public bool StopGrab()
//        {
//            try
//            {
//                if (m_Xfer == null || !m_Xfer.Initialized || !m_Xfer.Freeze()) return false;
//                bool isOK = m_Xfer.Abort();
//                if (m_Buffers != null) m_Buffers.Clear();
//                return isOK;
//            }
//            catch (Exception ee)
//            {
//                LogHelper.Error("dalsa相机停止采集出错", ee);
//                return false;
//            }
//        }
//        public void CameraClose()
//        {
//            m_Xfer?.Disconnect();
//            DestroyObjects();
//            DisposeObjects();
//        }
//        public void DestroyObjects()
//        {

//            if (m_Xfer != null && m_Xfer.Initialized)
//                m_Xfer.Destroy();
//            if (m_Buffers != null && m_Buffers.Initialized)
//                m_Buffers.Destroy();
//            if (m_Acq != null && m_Xfer.Initialized)
//                m_Acq.Destroy();
//            if (m_AcqDevice != null && m_AcqDevice.Initialized)
//                m_AcqDevice.Destroy();
//        }

//        public void DisposeObjects()
//        {

//            if (m_Xfer != null)
//            { m_Xfer.Dispose(); m_Xfer = null; }
//            if (m_Buffers != null)
//            { m_Buffers.Dispose(); m_Buffers = null; }
//            if (m_Acq != null)
//                m_Acq.Dispose();

//            if (m_AcqDevice != null)
//            { m_AcqDevice.Dispose(); m_AcqDevice = null; }
//        }

//        [DllImport("kernel32.dll")]
//        public static extern void CopyMemory(IntPtr Destination, IntPtr add, int Length);

//        public FrameTriggerMode GetFrameTriggerMode()
//        {
//            m_Acq.GetParameter(SapAcquisition.Prm.EXT_FRAME_TRIGGER_ENABLE, out int prm);
//            if (prm == 0)
//            {
//                return FrameTriggerMode.InterSoftTrigger;
//            }
//            else
//            {
//                return FrameTriggerMode.ExternalTrigger;
//            }
//        }

//        public LineTriggerMode GetLineTriggerMode()
//        {
//            m_Acq.GetParameter(SapAcquisition.Prm.SHAFT_ENCODER_ENABLE, out int val);
//            if (val == 1)
//            {
//                return LineTriggerMode.ShaftEncoder;
//            }
//            else
//            {
//                return LineTriggerMode.InterTrigger;
//            }
//        }

//        public enum PinState
//        {
//            Low = 0,
//            High = 1
//        }

//        /// <summary>
//        /// 内部触发模式
//        /// </summary>
//        public enum LineTriggerMode
//        {
//            InterTrigger, //内部行触发
//            ShaftEncoder  //编码器触发
//        }

//        /// <summary>
//        /// IO类型
//        /// </summary>
//        public enum IOType
//        {
//            Input,
//            Output,
//        }

//        public enum FrameTriggerMode
//        {
//            InterSoftTrigger,
//            ExternalTrigger,
//            Continue
//        }

//        public enum DalsaDeviceType
//        {
//            CameraLink,
//            HS
//        }
//    }
//}
