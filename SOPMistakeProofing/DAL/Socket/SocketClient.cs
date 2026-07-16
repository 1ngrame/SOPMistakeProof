using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SOPMistakeProofing.DAL
{
    public class SocketClient
    {
        public GetSocketMsg ClientGetMsg;
        #region TCP客户端
        //Socket对象
        Socket sockClient = null;

        //接收线程
        Thread thrClient = null;

        //运行标志位
        private bool IsRunning = true;

        //TCPIP连接成功标志
        public bool IsConnect = false;

        string ip;

        string port;

        public SocketClient(string ip,string port)
        {
            this.ip = ip;
            this.port = port;

            #region TCP Cliect线程
            //TCP Cliect线程
            thrClient = new Thread(ReceiceMsg);
            thrClient.IsBackground = true;
            thrClient.Start();
            #endregion
        }

        #region 接收消息
        int getID = -1;
        /// <summary>
        /// 接收消息
        /// </summary>
        private void ReceiceMsg()
        {
            while (IsRunning)
            {
                Thread.Sleep(5);
                if (IsConnect)
                {
                    //定义一个2M缓冲区
                    byte[] arrMsgRec = new byte[1024 * 1024 * 2];

                    int length = -1;

                    try
                    {
                        length = sockClient.Receive(arrMsgRec);
                    }
                    catch (SocketException)
                    {
                        IsConnect = false;
                        //break;
                    }
                    catch (Exception ex)
                    {
                        IsConnect = false;
                        //break;
                    }

                    if (length == 0)
                    {
                        IsConnect = false;
                        //break;
                    }

                    if (length > 0)
                    {
                        string strMsg = Encoding.UTF8.GetString(arrMsgRec, 0, length);
                        ClientGetMsg(strMsg);
                    }
                }
                else
                {
                    ConnectServer();
                }
            }
        }

        //连接服务器
        private bool ConnectServer()
        {
            IPAddress address = IPAddress.Parse(ip);

            IPEndPoint Ipe = new IPEndPoint(address, int.Parse(port));

            sockClient = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

            try
            {
                sockClient.Connect(Ipe);
                IsConnect = true;
            }
            catch (Exception ex)
            {
                IsConnect = false;
            }
            return IsConnect;
        }
        #endregion

        #endregion

        #region 发送消息
        /// <summary>
        /// 发送消息
        /// </summary>
        /// <param name="str"></param>
        public void SendMsg(string str)
        {
            if (IsConnect == false)
            {
                return;
            }

            string strMsg = str;

            if (strMsg == string.Empty)
            {
                return;
            }

            byte[] arrMsg = Encoding.UTF8.GetBytes(strMsg);

            sockClient.Send(arrMsg);
  
        }
        #endregion

        #region 关闭事件
        /// <summary>
        /// 关闭
        /// </summary>
        public void CloseSocket()
        {
            IsRunning = false;
            if (IsConnect)
            {
                sockClient.Shutdown(SocketShutdown.Both);
                sockClient?.Close();
            }
        }
        #endregion

        public bool GetState()
        {
            return IsConnect;
        }

    }
}
