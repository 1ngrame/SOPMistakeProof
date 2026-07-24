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
    public delegate void GetSocketMsg(string msg);
    public class SocketServer
    {
        #region Scoket通讯

        #region 变量
        //创建套接字
        Socket sock = null;

        //创建负责监听客户端连接的线程
        Thread threadListen = null;

        //创建URL与Socket的字典集合
        Dictionary<string, Socket> DicSocket = new Dictionary<string, Socket>();

        //创建获取IP和URL字典
        Dictionary<string, string> Dic_Ip_Socket = new Dictionary<string, string>();

        //Socket机械手服务端
        bool isConnectServer = false;

        public GetSocketMsg getSocketMsg;

        #endregion

        #region 1-开始监听
        /// <summary>
        /// 开始监听
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public bool StartServer(string ip,string port)
        {
            //创建负责监听的套接字，注意其中参数：IPV4 字节流 TCP
            sock = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

            IPAddress address = IPAddress.Parse(ip); //"192.168.0.124"

            //根据IPAddress以及端口号创建IPE对象
            IPEndPoint endpoint = new IPEndPoint(address, int.Parse(port)); //"3000"

            try
            {
                sock.Bind(endpoint);
                isConnectServer = true;
            }
            catch (Exception ex)
            {
                isConnectServer = false;
            }

            if (isConnectServer)
            {
                sock.Listen(10);
                threadListen = new Thread(ListenConnecting);
                threadListen.IsBackground = true;
                threadListen.Start();
            }

            return isConnectServer;

        }
        #endregion

        #region 监听线程
        bool start = true;
        /// <summary>
        /// 监听线程
        /// </summary>
        private void ListenConnecting()
        {
            while (start)
            {
                //一旦监听到一个客户端的连接，将会创建一个与该客户端连接的套接字
                Socket sockClient = sock.Accept();

                string client = sockClient.RemoteEndPoint.ToString();

                DicSocket.Add(client, sockClient);

                IPEndPoint ip_Info = (IPEndPoint)sockClient.RemoteEndPoint;

                if (Dic_Ip_Socket.Keys.Contains(ip_Info.Address.ToString()))
                {
                    Dic_Ip_Socket[ip_Info.Address.ToString()] = client;
                }
                else
                {
                    Dic_Ip_Socket.Add(ip_Info.Address.ToString(), client);
                }


                //AddListView(client + "上线了", 0);

                //开启接受线程
                Thread thr = new Thread(ReceiveMsg);
                thr.IsBackground = true;
                thr.Start(sockClient);

            }
        }
        #endregion

        #region 接收线程
        /// <summary>
        /// 接收线程
        /// </summary>
        /// <param name="sockClient"></param>
        private void ReceiveMsg(object sockClient)
        {
            Socket sckclient = sockClient as Socket;
            while (true)
            {
                //定义一个2M缓冲区
                byte[] arrMsgRec = new byte[1024 * 1024 * 100];

                int length = -1;

                try
                {
                    length = sckclient.Receive(arrMsgRec);
                }
                catch (Exception)
                {
                    string str = sckclient.RemoteEndPoint.ToString();
                    //AddListView(str + "下线了！", 1);

                    DicSocket.Remove(str);

                    IPEndPoint ip_Info = (IPEndPoint)sckclient.RemoteEndPoint;

                    if (Dic_Ip_Socket.Keys.Contains(ip_Info.Address.ToString()))
                    {
                        Dic_Ip_Socket.Remove(ip_Info.Address.ToString());
                    }

                    break;
                }

                if (length == 0)
                {
                    string str = sckclient.RemoteEndPoint.ToString();
                    //AddListView(str + "下线了！", 1);

                    DicSocket.Remove(str);

                    IPEndPoint ip_Info = (IPEndPoint)sckclient.RemoteEndPoint;

                    if (Dic_Ip_Socket.Keys.Contains(ip_Info.Address.ToString()))
                    {
                        Dic_Ip_Socket.Remove(ip_Info.Address.ToString());
                    }

                    break;
                }
                else
                {
                    string strMsg = Encoding.UTF8.GetString(arrMsgRec, 0, length);
                    string Msg = "[接收]  " + sckclient.RemoteEndPoint.ToString() + " " + strMsg;

                    getSocketMsg(strMsg);
                    //AddListView(Msg, 0);
                }
            }
        }
        #endregion

        #region 群发消息
        /// <summary>
        /// 群发消息
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        public void btn_SendToAll(string sendInfo, string robot="ALL") //"ALL"
        {
            string StrMsg = sendInfo;
            byte[] arrMsg = Encoding.UTF8.GetBytes(StrMsg);

            byte[] arrSend = new byte[arrMsg.Length];
            Buffer.BlockCopy(arrMsg, 0, arrSend, 0, arrMsg.Length);

            if (robot == "ALL")
            {
                foreach (string item in this.DicSocket.Keys)
                {
                    DicSocket[item].Send(arrSend);
                }
            }
            else
            {
                if (Dic_Ip_Socket.Keys.Contains(robot))
                {
                    DicSocket[Dic_Ip_Socket[robot]].Send(arrSend);
                }
                else
                {
                    LogHelper.Error("该IP掉线：" + robot + "，发送数据失败：" + sendInfo, null);
                }


                //switch (robot)
                //{
                //    case "A":
                //        string ipA = "192.168.0.254";
                //        if (Dic_Ip_Socket.Keys.Contains(ipA))
                //        {
                //            DicSocket[Dic_Ip_Socket[ipA]].Send(arrSend);
                //        }
                //        break;
                //    case "B":
                //        string ipB = "192.168.0.253";
                //        if (Dic_Ip_Socket.Keys.Contains(ipB))
                //        {
                //            DicSocket[Dic_Ip_Socket[ipB]].Send(arrSend);
                //        }
                //        break;
                //    case "C":
                //        string ipC = "192.168.0.252";
                //        if (Dic_Ip_Socket.Keys.Contains(ipC))
                //        {
                //            DicSocket[Dic_Ip_Socket[ipC]].Send(arrSend);
                //        }
                //        break;
                //    default:
                //        break;
                //}
            }

            //AddListView("[发送]     " + StrMsg, 0);

        }
        #endregion

        public int GetClientNumber()
        {
            return this.DicSocket.Keys.Count;
        }

        /// <summary>
        /// 判断是否在线
        /// </summary>
        /// <param name="ip"></param>
        /// <returns></returns>
        public bool IsIPOnLine(string ip)
        {
            return Dic_Ip_Socket.Keys.Contains(ip);
        }
        #endregion

        #region 关闭服务
        public void CloseServer()
        {
            start = false;
            try
            {
                sock.Shutdown(SocketShutdown.Both);
            }
            catch (Exception)
            {

            }

            if (threadListen != null && threadListen.IsAlive)
            {
                threadListen.Join(500);
            }

            try
            {
                sock.Close();
            }
            catch (Exception)
            {

            }

        }

        #endregion

    }
}
