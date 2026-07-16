using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;
using MvCamCtrl.NET;

namespace SOPMistakeProofing.Core.Camera.Services
{
	public class HikClass_Bitmap
	{
		int CamIndex;
		Thread hReceiveImageThreadHandle;
		private MyCamera m_pMyCamera;
		int nRet = MyCamera.MV_OK;
		MyCamera device;
		MyCamera.MV_CC_DEVICE_INFO_LIST m_pDeviceList;
		List<string> list = new List<string>();
		MyCamera.cbOutputExdelegate cbImage;
		bool m_bGrabbing = true;

		byte[] m_pDataForRed = new byte[20 * 1024 * 1024];
		byte[] m_pDataForGreen = new byte[20 * 1024 * 1024];
		byte[] m_pDataForBlue = new byte[20 * 1024 * 1024];
		uint g_nPayloadSize = 0;

		//对图像定义一个委托事件，为了主窗口提取Bitmap
		public delegate void CameraImageDelegate(Bitmap objIGrab);
		public event CameraImageDelegate CameraImageEvent;

		public HikClass_Bitmap()
		{
			//相机初始化
			//device = new MyCamera();
			m_pDeviceList = new MyCamera.MV_CC_DEVICE_INFO_LIST();
			//cbImage = new MyCamera.cbOutputExdelegate(ImageCallBack);
			hReceiveImageThreadHandle = new Thread(ReceiveImageWorkThread);
			hReceiveImageThreadHandle.IsBackground = true;
		}

		//初始化相机
		public bool CameraInital(string cameraid, int camIndex)
		{
			CamIndex = camIndex;
			//枚举相机
			list = GetCameraList();

			int nRet = -1;
			int index = -1;
			index = list.FindIndex(item => item.Equals(cameraid));

			if (index == -1)
			{
				return false;
			}

			// ch:获取选择的设备信息 | en:Get selected device information
			MyCamera.MV_CC_DEVICE_INFO device =
							(MyCamera.MV_CC_DEVICE_INFO)Marshal.PtrToStructure(m_pDeviceList.pDeviceInfo[index],
																														typeof(MyCamera.MV_CC_DEVICE_INFO));


			// ch:打开设备 | en:Open device
			if (null == m_pMyCamera)
			{
				m_pMyCamera = new MyCamera();
				if (null == m_pMyCamera)
				{
					return false;
				}
			}

			nRet = m_pMyCamera.MV_CC_CreateDevice_NET(ref device);
			if (MyCamera.MV_OK != nRet)
			{
				return false;
			}

			nRet = m_pMyCamera.MV_CC_OpenDevice_NET();
			if (MyCamera.MV_OK != nRet)
			{
				m_pMyCamera.MV_CC_DestroyDevice_NET();
				ShowErrorMsg("Device open fail!", nRet);
				return false;
			}
			#region 暂时不用
			// ch:探测网络最佳包大小(只对GigE相机有效) | en:Detection network optimal package size(It only works for the GigE camera)
			if (device.nTLayerType == MyCamera.MV_GIGE_DEVICE)
			{
				int nPacketSize = m_pMyCamera.MV_CC_GetOptimalPacketSize_NET();
				if (nPacketSize > 0)
				{
					nRet = m_pMyCamera.MV_CC_SetIntValue_NET("GevSCPSPacketSize", (uint)nPacketSize);
					if (nRet != MyCamera.MV_OK)
					{
						Console.WriteLine("Warning: Set Packet Size failed {0:x8}", nRet);
					}
				}
				else
				{
					Console.WriteLine("Warning: Get Packet Size failed {0:x8}", nPacketSize);
				}
			}
			#endregion

			MyCamera.MVCC_INTVALUE stParam = new MyCamera.MVCC_INTVALUE();
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("PayloadSize", ref stParam);
			if (MyCamera.MV_OK != nRet)
			{
				MessageBox.Show("Get PayloadSize Fail");
				return false;
			}
			g_nPayloadSize = stParam.nCurValue;

			// ch:获取高 || en: Get Height
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("Height", ref stParam);
			if (MyCamera.MV_OK != nRet)
			{
				MessageBox.Show("Get Height Fail");
				return false;
			}
			uint nHeight = stParam.nCurValue;

			// ch:获取宽 || en: Get Width
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("Width", ref stParam);
			if (MyCamera.MV_OK != nRet)
			{
				MessageBox.Show("Get Width Fail");
				return false;
			}
			uint nWidth = stParam.nCurValue;

			m_pDataForRed = new byte[nWidth * nHeight];
			m_pDataForGreen = new byte[nWidth * nHeight];
			m_pDataForBlue = new byte[nWidth * nHeight];

			//注册回调函数
			m_pMyCamera.MV_CC_RegisterImageCallBackEx_NET(cbImage, IntPtr.Zero);

			// ch:设置采集连续模式 | en:Set Continues Aquisition Mode
			// m_pMyCamera.MV_CC_SetEnumValue_NET("AcquisitionMode", 2);// ch:工作在连续模式 | en:Acquisition On Continuous Mode
			m_pMyCamera.MV_CC_SetEnumValue_NET("TriggerMode", 1);    // ch:连续模式 | en:Continuous

			//bnGetParam_Click(null, null);// ch:获取参数 | en:Get parameters

			//Thread.Sleep(5);
			//镜像X Y 和gama关闭
			//m_pMyCamera.MV_CC_SetBoolValue_NET("ReverseX", false);
			//Thread.Sleep(5);

			//m_pMyCamera.MV_CC_SetBoolValue_NET("ReverseY", false);

			//Thread.Sleep(5);
			//m_pMyCamera.MV_CC_SetBoolValue_NET("GammaEnable", false);

			//开启取图流
			ContinuousShotInitial();

			//设置白平衡相关参数
			//m_pMyCamera.MV_CC_SetEnumValue_NET("BalanceWhiteAuto", 0);//关闭相机白平衡

			//m_pMyCamera.MV_CC_SetEnumValue_NET("BalanceRatioSelector", 0);//red
			//m_pMyCamera.MV_CC_SetIntValue_NET("BalanceRatio", 1552);

			//m_pMyCamera.MV_CC_SetEnumValue_NET("BalanceRatioSelector", 1);//green
			//m_pMyCamera.MV_CC_SetIntValue_NET("BalanceRatio", 1024);

			//m_pMyCamera.MV_CC_SetEnumValue_NET("BalanceRatioSelector", 2);//blue
			//m_pMyCamera.MV_CC_SetIntValue_NET("BalanceRatio", 2225);

			//m_pMyCamera.MV_CC_SetFloatValue_NET("AcquisitionFrameRate", 3);//采集帧率每秒3帧

			//设置相机最大曝光时间20000



			//开启采图线程
			hReceiveImageThreadHandle.Start(m_pMyCamera);

			return true;
		}
		//显示USB和网口的相机
		public List<string> GetCameraList()
		{
			//nRet = MyCamera.MV_CC_EnumDevices_NET(MyCamera.MV_CAMERALINK_DEVICE, ref stDevList);
			m_pDeviceList.nDeviceNum = 0;
			nRet = MyCamera.MV_CC_EnumDevices_NET(MyCamera.MV_GIGE_DEVICE | MyCamera.MV_USB_DEVICE, ref m_pDeviceList);

			for (int i = 0; i < m_pDeviceList.nDeviceNum; i++)
			{
				MyCamera.MV_CC_DEVICE_INFO device = (MyCamera.MV_CC_DEVICE_INFO)Marshal.PtrToStructure(m_pDeviceList.pDeviceInfo[i], typeof(MyCamera.MV_CC_DEVICE_INFO));
				if (device.nTLayerType == MyCamera.MV_GIGE_DEVICE)
				{
					IntPtr buffer = Marshal.UnsafeAddrOfPinnedArrayElement(device.SpecialInfo.stGigEInfo, 0);
					MyCamera.MV_GIGE_DEVICE_INFO gigeInfo = (MyCamera.MV_GIGE_DEVICE_INFO)Marshal.PtrToStructure(buffer, typeof(MyCamera.MV_GIGE_DEVICE_INFO));
					list.Add(gigeInfo.chUserDefinedName);
					//if (gigeInfo.chUserDefinedName != "")
					//{
					//    cbDeviceList.Items.Add("GigE: " + gigeInfo.chUserDefinedName + " (" + gigeInfo.chSerialNumber + ")");
					//}
					//else
					//{
					//    cbDeviceList.Items.Add("GigE: " + gigeInfo.chManufacturerName + " " + gigeInfo.chModelName + " (" + gigeInfo.chSerialNumber + ")");
					//}
				}
				else if (device.nTLayerType == MyCamera.MV_USB_DEVICE)
				{
					IntPtr buffer = Marshal.UnsafeAddrOfPinnedArrayElement(device.SpecialInfo.stUsb3VInfo, 0);
					MyCamera.MV_USB3_DEVICE_INFO usbInfo = (MyCamera.MV_USB3_DEVICE_INFO)Marshal.PtrToStructure(buffer, typeof(MyCamera.MV_USB3_DEVICE_INFO));
					list.Add(usbInfo.chUserDefinedName);
					//if (usbInfo.chUserDefinedName != "")
					//{
					//    cbDeviceList.Items.Add("USB: " + usbInfo.chUserDefinedName + " (" + usbInfo.chSerialNumber + ")");
					//}
					//else
					//{
					//    cbDeviceList.Items.Add("USB: " + usbInfo.chManufacturerName + " " + usbInfo.chModelName + " (" + usbInfo.chSerialNumber + ")");
					//}
				}
			}

			return list;
		}

		// ch:显示错误信息 | en:Show error message
		private void ShowErrorMsg(string csMessage, int nErrorNum)
		{
			string errorMsg;
			if (nErrorNum == 0)
			{
				errorMsg = csMessage;
			}
			else
			{
				errorMsg = csMessage + ": Error =" + String.Format("{0:X}", nErrorNum);
			}

			switch (nErrorNum)
			{
				case MyCamera.MV_E_HANDLE: errorMsg += " Error or invalid handle "; break;
				case MyCamera.MV_E_SUPPORT: errorMsg += " Not supported function "; break;
				case MyCamera.MV_E_BUFOVER: errorMsg += " Cache is full "; break;
				case MyCamera.MV_E_CALLORDER: errorMsg += " Function calling order error "; break;
				case MyCamera.MV_E_PARAMETER: errorMsg += " Incorrect parameter "; break;
				case MyCamera.MV_E_RESOURCE: errorMsg += " Applying resource failed "; break;
				case MyCamera.MV_E_NODATA: errorMsg += " No data "; break;
				case MyCamera.MV_E_PRECONDITION: errorMsg += " Precondition error, or running environment changed "; break;
				case MyCamera.MV_E_VERSION: errorMsg += " Version mismatches "; break;
				case MyCamera.MV_E_NOENOUGH_BUF: errorMsg += " Insufficient memory "; break;
				case MyCamera.MV_E_UNKNOW: errorMsg += " Unknown error "; break;
				case MyCamera.MV_E_GC_GENERIC: errorMsg += " General error "; break;
				case MyCamera.MV_E_GC_ACCESS: errorMsg += " Node accessing condition error "; break;
				case MyCamera.MV_E_ACCESS_DENIED: errorMsg += " No permission "; break;
				case MyCamera.MV_E_BUSY: errorMsg += " Device is busy, or network disconnected "; break;
				case MyCamera.MV_E_NETER: errorMsg += " Network error "; break;
			}

			MessageBox.Show(errorMsg, "PROMPT");
		}


		//连续采集初始化
		public void ContinuousShotInitial()
		{
			int nRet;
			// ch:开启抓图 | en:start grab
			nRet = m_pMyCamera.MV_CC_StartGrabbing_NET();
			if (MyCamera.MV_OK != nRet)
			{
				MessageBox.Show("Start Grabbing Fail");
				return;
			}
		}

		//连续采集
		public void ContinuousShot()
		{
			m_pMyCamera.MV_CC_SetEnumValue_NET("AcquisitionMode", 2);// ch:工作在连续模式 | en:Acquisition On Continuous Mode
			m_pMyCamera.MV_CC_SetEnumValue_NET("TriggerMode", 0);    // ch:连续模式 | en:Continuous
			m_bGrabbing = true;
		}

		//采集图像线程
		public void ReceiveImageWorkThread(object obj)
		{
			int nRet = MyCamera.MV_OK;
			MyCamera device = obj as MyCamera;
			MyCamera.MV_FRAME_OUT_INFO_EX pFrameInfo = new MyCamera.MV_FRAME_OUT_INFO_EX();
			IntPtr pData = Marshal.AllocHGlobal((int)g_nPayloadSize * 3);
			if (pData == IntPtr.Zero)
			{
				return;
			}
			IntPtr pImageBuffer = Marshal.AllocHGlobal((int)g_nPayloadSize * 3);
			if (pImageBuffer == IntPtr.Zero)
			{
				return;
			}

			uint nDataSize = g_nPayloadSize * 3;
			Bitmap bmp = null;
			//HObject Hobj = new HObject();
			IntPtr RedPtr = IntPtr.Zero;
			IntPtr GreenPtr = IntPtr.Zero;
			IntPtr BluePtr = IntPtr.Zero;
			IntPtr pTemp = IntPtr.Zero;
			//m_bGrabbing
			while (m_bGrabbing)
			{
				nRet = device.MV_CC_GetOneFrameTimeout_NET(pData, nDataSize, ref pFrameInfo, 1000);
				if (MyCamera.MV_OK == nRet)
				{
					if (IsColorPixelFormat(pFrameInfo.enPixelType))//彩色相机
					{
						if (pFrameInfo.enPixelType == MyCamera.MvGvspPixelType.PixelType_Gvsp_RGB8_Packed)
						{
							pTemp = pData;
						}
						else
						{
							nRet = ConvertToRGB(obj, pData, pFrameInfo.nHeight, pFrameInfo.nWidth, pFrameInfo.enPixelType, pImageBuffer);
							if (MyCamera.MV_OK != nRet)
							{
								return;
							}
							pTemp = pImageBuffer;
						}

                        unsafe
						{
							byte* pBufForSaveImage = (byte*)pTemp;

							UInt32 nSupWidth = (pFrameInfo.nWidth + (UInt32)3) & 0xfffffffc;

							for (int nRow = 0; nRow < pFrameInfo.nHeight; nRow++)
							{
								for (int col = 0; col < pFrameInfo.nWidth; col++)
								{
									m_pDataForRed[nRow * nSupWidth + col] = pBufForSaveImage[nRow * pFrameInfo.nWidth * 3 + (3 * col)];
									m_pDataForGreen[nRow * nSupWidth + col] = pBufForSaveImage[nRow * pFrameInfo.nWidth * 3 + (3 * col + 1)];
									m_pDataForBlue[nRow * nSupWidth + col] = pBufForSaveImage[nRow * pFrameInfo.nWidth * 3 + (3 * col + 2)];
								}
							}
						}

						RedPtr = Marshal.UnsafeAddrOfPinnedArrayElement(m_pDataForRed, 0);
						GreenPtr = Marshal.UnsafeAddrOfPinnedArrayElement(m_pDataForGreen, 0);
						BluePtr = Marshal.UnsafeAddrOfPinnedArrayElement(m_pDataForBlue, 0);

						try
						{
							bmp = BitmapFromPlanarRGB(redPtr: RedPtr, greenPtr: GreenPtr, bluePtr: BluePtr,
								width: pFrameInfo.nWidth, height: pFrameInfo.nHeight);
							//HOperatorSet.GenImage3Extern(out Hobj, (HTuple)"byte", pFrameInfo.nWidth, pFrameInfo.nHeight,
							//										(new HTuple(RedPtr)), (new HTuple(GreenPtr)), (new HTuple(BluePtr)), IntPtr.Zero);
						}
						catch (System.Exception ex)
						{
							MessageBox.Show(ex.ToString());
						}
					}
					else if (IsMonoPixelFormat(pFrameInfo.enPixelType))//黑白相机
					{
						if (pFrameInfo.enPixelType == MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono8)
						{
							pTemp = pData;
						}
						else
						{
							nRet = ConvertToMono8(device, pData, pImageBuffer, pFrameInfo.nHeight, pFrameInfo.nWidth, pFrameInfo.enPixelType);
							if (MyCamera.MV_OK != nRet)
							{
								return;
							}
							pTemp = pImageBuffer;
						}
						try
						{
							ConvertIntptr2Bitmap(out bmp, pData, pFrameInfo.nWidth, pFrameInfo.nHeight);
						}
						catch (System.Exception ex)
						{
							MessageBox.Show(ex.ToString());
							return;
						}
					}
					else
					{
						continue;
					}
					//委托事件
					CameraImageEvent(bmp);
				}
				else
				{
					continue;
				}
			}
			if (pData != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(pData);
			}
			if (pImageBuffer != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(pImageBuffer);
			}
			return;
		}

		//软触发初始化
		public void SoftwareInital()
		{
			int nRet = MyCamera.MV_OK;
			// 设置触发
			nRet = m_pMyCamera.MV_CC_SetEnumValue_NET("TriggerMode", 1);
			if (nRet != MyCamera.MV_OK)
			{
				MessageBox.Show("Set TriggerMode Fail");
				return;
			}

			//设置软触发
			nRet = m_pMyCamera.MV_CC_SetEnumValue_NET("TriggerSource", 7);
			if (nRet != MyCamera.MV_OK)
			{
				MessageBox.Show("Set TriggerSource Fail");
				return;
			}
		}

		//软触发
		public void SoftwareExe()
		{
			nRet = m_pMyCamera.MV_CC_SetCommandValue_NET("TriggerSoftware");
			if (MyCamera.MV_OK != nRet)
			{
				MessageBox.Show($"Trigger Fail,nRet:{nRet}");
			}
			m_bGrabbing = true;
		}

		//关闭相机---暂时不用
		public void CameraClose()
		{
			if (m_bGrabbing)
			{
				m_bGrabbing = false;
				// ch:停止抓图 || en:Stop grab image
				m_pMyCamera.MV_CC_StopGrabbing_NET();

			}

			// ch:关闭设备 || en: Close device
			m_pMyCamera.MV_CC_CloseDevice_NET();
			m_pMyCamera.MV_CC_DestroyDevice_NET();

			m_bGrabbing = false;
		}

		//设置曝光
		public void SetExpoure(string expoureNum)
		{
			int nRet;

			try
			{
				m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 0);
				float.Parse(expoureNum);
			}
			catch
			{
				ShowErrorMsg("Please enter correct type of expTime!", 0);
				return;
			}


			nRet = m_pMyCamera.MV_CC_SetFloatValue_NET("ExposureTime", float.Parse(expoureNum));
			if (nRet != MyCamera.MV_OK)
			{
				ShowErrorMsg("Set Exposure Time Fail!", nRet);
			}

			//m_pMyCamera.MV_CC_SetEnumValue_NET("GainAuto", 0);
			//nRet = m_pMyCamera.MV_CC_SetFloatValue_NET("Gain", float.Parse(tbGain.Text));
			//if (nRet != MyCamera.MV_OK)
			//{
			//    ShowErrorMsg("Set Gain Fail!", nRet);
			//}

			//nRet = m_pMyCamera.MV_CC_SetFloatValue_NET("AcquisitionFrameRate", float.Parse(tbFrameRate.Text));
			//if (nRet != MyCamera.MV_OK)
			//{
			//    ShowErrorMsg("Set Frame Rate Fail!", nRet);
			//}
		}
		//获取曝光
		public string GetExposure()
		{
			MyCamera.MVCC_FLOATVALUE value = new MyCamera.MVCC_FLOATVALUE();
			int nRet;
			nRet = m_pMyCamera.MV_CC_GetFloatValue_NET("ExposureTime", ref value);
			if (nRet != MyCamera.MV_OK)
			{
				MessageBox.Show($"获取相机曝光失败,nret:{nRet}");
				return null;
			}
			if (value.fCurValue > 20000)
			{
				SetExpoure("20000");
			}

			return value.fCurValue.ToString();
		}

		//设置增益
		public void SetGain(string gainNum)
		{
			int nRet;
			m_pMyCamera.MV_CC_SetEnumValue_NET("GainAuto", 0);
			try
			{
				nRet = m_pMyCamera.MV_CC_SetFloatValue_NET("Gain", float.Parse(gainNum));
			}
			catch (Exception ee)
			{
				MessageBox.Show(ee.Message);
			}
		}

		//获取增益
		public string GetGain()
		{
			MyCamera.MVCC_FLOATVALUE value = new MyCamera.MVCC_FLOATVALUE();
			int nRet;
			nRet = m_pMyCamera.MV_CC_GetFloatValue_NET("Gain", ref value);

			if (nRet != MyCamera.MV_OK)
			{
				return null;
			}
			return value.ToString();
		}

		//获取触发模式：0--连续模式，1--触发模式
		public uint GetTriggerMode()
		{
			try
			{
				MyCamera.MVCC_ENUMVALUE value = new MyCamera.MVCC_ENUMVALUE();
				int nRet = m_pMyCamera.MV_CC_GetEnumValue_NET("TriggerMode", ref value);

				return value.nCurValue;
			}
			catch
			{
				return 2;
			}
		}

		//获取触发源
		public uint GetTriggerSource()
		{
			try
			{
				MyCamera.MVCC_ENUMVALUE value = new MyCamera.MVCC_ENUMVALUE();
				int nRet = m_pMyCamera.MV_CC_GetEnumValue_NET("TriggerSource", ref value);

				return value.nCurValue;
			}
			catch
			{
				return 2;
			}
		}

		public void SetTriggerMode(uint val)
		{
			try
			{
				// 设置触发
				nRet = m_pMyCamera.MV_CC_SetEnumValue_NET("TriggerMode", val);
			}
			catch
			{
			}
		}

		//设置亮度
		public void SetBrightness(string brightnessNum)
		{
			uint num = uint.Parse(brightnessNum);
			if (num < 0 || num > 255)
			{
				ShowErrorMsg("Please enter correct type of brightness!", 0);
				return;
			}

			m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 2);//连续自动曝光

			int nRet = m_pMyCamera.MV_CC_SetIntValue_NET("Brightness", num);

			if (nRet != MyCamera.MV_OK)
			{
				ShowErrorMsg("Set Brightness Fail!", nRet);
				return;
			}

			m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 0);//关闭连续自动曝光

		}

		//获取亮度
		public int GetBrightness()
		{
			m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 2);//连续自动曝光

			MyCamera.MVCC_INTVALUE value = new MyCamera.MVCC_INTVALUE();
			int nRet;
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("Brightness", ref value);
			if (nRet != MyCamera.MV_OK)
			{
				ShowErrorMsg("Set Brightness Fail!", nRet);
				return -1;
			}

			m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 0);//关闭连续自动曝光

			return int.Parse(value.ToString());
		}

		public int GetCameraROIInfo(out int offsetX, out int offsetY)
		{
			offsetX = 0; offsetY = 0;
			MyCamera.MVCC_INTVALUE value = new MyCamera.MVCC_INTVALUE();
			int nRet;
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("OffsetX", ref value);
			if (nRet != MyCamera.MV_OK)
			{
				ShowErrorMsg("Get OffsetX Fail!", nRet);
				return -1;
			}
			offsetX = int.Parse(value.nCurValue.ToString());
			nRet = m_pMyCamera.MV_CC_GetIntValue_NET("OffsetY", ref value);
			if (nRet != MyCamera.MV_OK)
			{
				ShowErrorMsg("Get OffsetY Fail!", nRet);
				return -1;
			}
			offsetY = int.Parse(value.nCurValue.ToString());

			return 0;
		}

		//设置AOI
		public void SetAOI(uint width, uint height, uint offsetX, uint offsetY, uint bright)
		{
			try
			{
				m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", 2);//设置连续曝光
																															//设置aoi1
				m_pMyCamera.MV_CC_SetEnumValue_NET("AutoFunctionAOISelector", 0);
				int ret = m_pMyCamera.MV_CC_SetIntValue_NET("AutoFunctionAOIWidth", width / 8 * 8);
				m_pMyCamera.MV_CC_SetIntValue_NET("AutoFunctionAOIHeight", height / 2 * 2);
				m_pMyCamera.MV_CC_SetIntValue_NET("AutoFunctionAOIOffsetX", offsetX / 2 * 2);
				m_pMyCamera.MV_CC_SetIntValue_NET("AutoFunctionAOIOffsetY", offsetY / 2 * 2);

				m_pMyCamera.MV_CC_SetBoolValue_NET("AutoFunctionAOIUsageIntensity", true);

				//设置亮度
				m_pMyCamera.MV_CC_SetIntValue_NET("Brightness", bright);
			}
			catch (Exception ee)
			{
				MessageBox.Show("设置AOI失败" + ee.Message);
				return;
			}

		}

		public void GetAOI(out uint width, out uint height, out uint offsetX, out uint offsetY, out uint bright)
		{
			width = 0; height = 0; offsetX = 0; offsetY = 0; bright = 0;
			try
			{
				MyCamera.MVCC_INTVALUE pvalue = new MyCamera.MVCC_INTVALUE();
				m_pMyCamera.MV_CC_GetIntValue_NET("AutoFunctionAOIWidth", ref pvalue);
				width = uint.Parse(pvalue.nCurValue.ToString());
				m_pMyCamera.MV_CC_GetIntValue_NET("AutoFunctionAOIHeight", ref pvalue);
				height = uint.Parse(pvalue.nCurValue.ToString());
				m_pMyCamera.MV_CC_GetIntValue_NET("AutoFunctionAOIOffsetX", ref pvalue);
				offsetX = uint.Parse(pvalue.nCurValue.ToString());
				m_pMyCamera.MV_CC_GetIntValue_NET("AutoFunctionAOIOffsetY", ref pvalue);
				offsetY = uint.Parse(pvalue.nCurValue.ToString());
				m_pMyCamera.MV_CC_GetIntValue_NET("Brightness", ref pvalue);
				bright = uint.Parse(pvalue.nCurValue.ToString());

			}
			catch (Exception ee)
			{
				MessageBox.Show("获取AOI失败" + ee.Message);
				return;
			}
		}

		//设置自动曝光,0：关闭；1：一次；2：连续
		public void SetAutoExp(uint mode)
		{
			int nret = m_pMyCamera.MV_CC_SetEnumValue_NET("ExposureAuto", mode);
			if (nret != MyCamera.MV_OK)
			{
				MessageBox.Show("设置自动曝光失败");
				return;
			}
		}

		/// <summary>
		/// 保存相机配置文件
		/// </summary>
		/// <param name="path"></param>
		/// <returns></returns>
		public bool IniFileSave(string path)
		{
			int nRet = m_pMyCamera.MV_CC_FeatureSave_NET(path);
			if (nRet != MyCamera.MV_OK)
			{
				return false;
			}
			return true;
		}

		/// <summary>
		/// 加载相机配置文件
		/// </summary>
		/// <param name="path"></param>
		/// <returns></returns>
		public bool IniFileLoad(string path)
		{
			int nRet = m_pMyCamera.MV_CC_FeatureLoad_NET(path);
			if (nRet != MyCamera.MV_OK)
			{
				return false;
			}
			return true;
		}

		public void ConvertIntptr2Bitmap(out Bitmap bmp, IntPtr pTemp, int width, int height)
		{
			bmp = null;
			try
			{				
				// 源数据每行紧凑存储，字节数 = width
				int srcRowBytes = width;

				// Bitmap stride 必须按 4 字节对齐
				int stride = ((width + 3) / 4) * 4;
				int destLen = stride * height;
				byte[] dest = new byte[destLen];

				// 把每行从非托管内存复制到 dest（按 stride 填充每行）
				for (int y = 0; y < height; y++)
				{
					long srcOffset = (long)pTemp + (long)y * srcRowBytes;
					IntPtr srcRowPtr = new IntPtr(srcOffset);
					Marshal.Copy(srcRowPtr, dest, y * stride, srcRowBytes);
					// 其余字节（如果 stride>width）保留为 0
				}

				// 创建 8bpp 位图并拷贝像素
				Bitmap tmpBmp = new Bitmap(width, height, PixelFormat.Format8bppIndexed);
				var bmpData = tmpBmp.LockBits(new Rectangle(0, 0, width, height),
																			ImageLockMode.WriteOnly,
																			tmpBmp.PixelFormat);
				try
				{
					Marshal.Copy(dest, 0, bmpData.Scan0, destLen);
				}
				finally
				{
					tmpBmp.UnlockBits(bmpData);
				}
				// 设置灰度调色板（必需：Format8bppIndexed 无默认灰度）
				ColorPalette pal = tmpBmp.Palette;
				for (int i = 0; i < 256; i++)
				{
					pal.Entries[i] = Color.FromArgb(i, i, i);
				}
				tmpBmp.Palette = pal;

				bmp = tmpBmp;
			}
			catch (System.Exception ex)
			{
				MessageBox.Show(ex.ToString());
				return ;
			}
		}
		/// <summary>
		/// 从平面 R/G/B 指针生成 24bpp Bitmap（输入通道按行连续，长度 = width*height）
		/// </summary>
		public Bitmap BitmapFromPlanarRGB(IntPtr redPtr, IntPtr greenPtr, IntPtr bluePtr, int width, int height)
		{
			if (redPtr == IntPtr.Zero || greenPtr == IntPtr.Zero || bluePtr == IntPtr.Zero)
				throw new ArgumentNullException("color pointers");

			int pixelCount = width * height;
			int len = pixelCount;

			// 复制到托管数组（避免在内层循环用 Marshal.ReadByte）
			byte[] r = new byte[len];
			byte[] g = new byte[len];
			byte[] b = new byte[len];
			Marshal.Copy(redPtr, r, 0, len);
			Marshal.Copy(greenPtr, g, 0, len);
			Marshal.Copy(bluePtr, b, 0, len);

			Bitmap bmp = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
			var bd = bmp.LockBits(new Rectangle(0, 0, width, height),
														System.Drawing.Imaging.ImageLockMode.WriteOnly,
														bmp.PixelFormat);
			try
			{
				int stride = bd.Stride;
				byte[] dest = new byte[stride * height];

				for (int y = 0; y < height; y++)
				{
					int srcRow = y * width;
					int dstRow = y * stride;
					for (int x = 0; x < width; x++)
					{
						int s = srcRow + x;
						int d = dstRow + x * 3;
						// Bitmap 24bpp 是 BGR 排序
						dest[d + 0] = b[s];
						dest[d + 1] = g[s];
						dest[d + 2] = r[s];
					}
				}

				Marshal.Copy(dest, 0, bd.Scan0, dest.Length);
			}
			finally
			{
				bmp.UnlockBits(bd);
			}
			return bmp;
		}
		#region 图像处理方法
		private bool IsMonoPixelFormat(MyCamera.MvGvspPixelType enType)
		{
			switch (enType)
			{
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono8:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono10:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono10_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono12:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono12_Packed:
					return true;
				default:
					return false;
			}
		}

		private bool IsColorPixelFormat(MyCamera.MvGvspPixelType enType)
		{
			switch (enType)
			{
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_RGB8_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BGR8_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_RGBA8_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BGRA8_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_YUV422_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_YUV422_YUYV_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGR8:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerRG8:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGB8:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerBG8:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGB10:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGB10_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerBG10:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerBG10_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerRG10:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerRG10_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGR10:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGR10_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGB12:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGB12_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerBG12:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerBG12_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerRG12:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerRG12_Packed:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGR12:
				case MyCamera.MvGvspPixelType.PixelType_Gvsp_BayerGR12_Packed:
					return true;
				default:
					return false;
			}
		}

		public Int32 ConvertToMono8(object obj, IntPtr pInData, IntPtr pOutData, ushort nHeight, ushort nWidth, MyCamera.MvGvspPixelType nPixelType)
		{
			if (IntPtr.Zero == pInData || IntPtr.Zero == pOutData)
			{
				return MyCamera.MV_E_PARAMETER;
			}

			int nRet = MyCamera.MV_OK;
			MyCamera device = obj as MyCamera;
			MyCamera.MV_PIXEL_CONVERT_PARAM stPixelConvertParam = new MyCamera.MV_PIXEL_CONVERT_PARAM();

			stPixelConvertParam.pSrcData = pInData;//源数据
			if (IntPtr.Zero == stPixelConvertParam.pSrcData)
			{
				return -1;
			}

			stPixelConvertParam.nWidth = nWidth;//图像宽度
			stPixelConvertParam.nHeight = nHeight;//图像高度
			stPixelConvertParam.enSrcPixelType = nPixelType;//源数据的格式
			stPixelConvertParam.nSrcDataLen = (uint)(nWidth * nHeight * ((((uint)nPixelType) >> 16) & 0x00ff) >> 3);

			stPixelConvertParam.nDstBufferSize = (uint)(nWidth * nHeight * ((((uint)MyCamera.MvGvspPixelType.PixelType_Gvsp_RGB8_Packed) >> 16) & 0x00ff) >> 3);
			stPixelConvertParam.pDstBuffer = pOutData;//转换后的数据
			stPixelConvertParam.enDstPixelType = MyCamera.MvGvspPixelType.PixelType_Gvsp_Mono8;
			stPixelConvertParam.nDstBufferSize = (uint)(nWidth * nHeight * 3);

			nRet = device.MV_CC_ConvertPixelType_NET(ref stPixelConvertParam);//格式转换
			if (MyCamera.MV_OK != nRet)
			{
				return -1;
			}

			return nRet;
		}

		public Int32 ConvertToRGB(object obj, IntPtr pSrc, ushort nHeight, ushort nWidth, MyCamera.MvGvspPixelType nPixelType, IntPtr pDst)
		{
			if (IntPtr.Zero == pSrc || IntPtr.Zero == pDst)
			{
				return MyCamera.MV_E_PARAMETER;
			}

			int nRet = MyCamera.MV_OK;
			MyCamera device = obj as MyCamera;
			MyCamera.MV_PIXEL_CONVERT_PARAM stPixelConvertParam = new MyCamera.MV_PIXEL_CONVERT_PARAM();

			stPixelConvertParam.pSrcData = pSrc;//源数据
			if (IntPtr.Zero == stPixelConvertParam.pSrcData)
			{
				return -1;
			}

			stPixelConvertParam.nWidth = nWidth;//图像宽度
			stPixelConvertParam.nHeight = nHeight;//图像高度
			stPixelConvertParam.enSrcPixelType = nPixelType;//源数据的格式
			stPixelConvertParam.nSrcDataLen = (uint)(nWidth * nHeight * ((((uint)nPixelType) >> 16) & 0x00ff) >> 3);

			stPixelConvertParam.nDstBufferSize = (uint)(nWidth * nHeight * ((((uint)MyCamera.MvGvspPixelType.PixelType_Gvsp_RGB8_Packed) >> 16) & 0x00ff) >> 3);
			stPixelConvertParam.pDstBuffer = pDst;//转换后的数据
			stPixelConvertParam.enDstPixelType = MyCamera.MvGvspPixelType.PixelType_Gvsp_RGB8_Packed;
			stPixelConvertParam.nDstBufferSize = (uint)nWidth * nHeight * 3;

			nRet = device.MV_CC_ConvertPixelType_NET(ref stPixelConvertParam);//格式转换
			if (MyCamera.MV_OK != nRet)
			{
				return -1;
			}

			return MyCamera.MV_OK;
		}
		#endregion
	}
}
