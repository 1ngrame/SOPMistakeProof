using System.ComponentModel;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 保存 PLC 通讯参数和整件周期信号地址；现场协议确认后可直接补全这些配置。
    /// </summary>
    public sealed class PlcVariables
    {
        /// <summary>是否启用 PLC 轮询；地址未确认前保持关闭。</summary>
        [Category("连接参数"), DisplayName("启用PLC")]
        [Description("仅在线模式下生效；关闭时软件不会连接PLC。")]
        public bool Enabled { get; set; }

        /// <summary>PLC 的 IPv4 地址或主机名。</summary>
        [Category("连接参数"), DisplayName("PLC IP地址")]
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>Siemens S7 TCP 端口，默认使用 102。</summary>
        [Category("连接参数"), DisplayName("TCP端口")]
        public int Port { get; set; } = 102;

        /// <summary>S7-1500 CPU 所在机架号，常规直连使用 0。</summary>
        [Category("连接参数"), DisplayName("机架号 Rack")]
        public byte Rack { get; set; }

        /// <summary>S7-1500 CPU 所在槽号，常规直连使用 1。</summary>
        [Category("连接参数"), DisplayName("槽号 Slot")]
        public byte Slot { get; set; } = 1;

        /// <summary>建立连接的超时时间，单位为毫秒。</summary>
        [Category("连接参数"), DisplayName("连接超时(ms)")]
        public int ConnectTimeoutMilliseconds { get; set; } = 3000;

        /// <summary>信号轮询周期，单位为毫秒。</summary>
        [Category("轮询参数"), DisplayName("轮询周期(ms)")]
        public int PollIntervalMilliseconds { get; set; } = 200;

        /// <summary>信号被视为有效触发时的布尔值。</summary>
        [Category("轮询参数"), DisplayName("有效电平")]
        public bool ActiveValue { get; set; } = true;

        /// <summary>工件 A 整件开始信号地址。</summary>
        [Category("工件A输入变量"), DisplayName("整件开始地址")]
        [Description("HSL Siemens布尔地址，例如 DB1.0、M100.0 或 I0.0。")]
        public string WorkpieceAStartAddress { get; set; } = string.Empty;

        /// <summary>工件 A 整件结束信号地址。</summary>
        [Category("工件A输入变量"), DisplayName("整件结束地址")]
        public string WorkpieceAEndAddress { get; set; } = string.Empty;

        /// <summary>工件 B 整件开始信号地址。</summary>
        [Category("工件B输入变量"), DisplayName("整件开始地址")]
        public string WorkpieceBStartAddress { get; set; } = string.Empty;

        /// <summary>工件 B 整件结束信号地址。</summary>
        [Category("工件B输入变量"), DisplayName("整件结束地址")]
        public string WorkpieceBEndAddress { get; set; } = string.Empty;

        /// <summary>预留布尔信号地址 1。</summary>
        [Category("预留变量"), DisplayName("预留布尔地址1")]
        public string ReservedSignal1Address { get; set; } = string.Empty;

        /// <summary>预留布尔信号地址 2。</summary>
        [Category("预留变量"), DisplayName("预留布尔地址2")]
        public string ReservedSignal2Address { get; set; } = string.Empty;

        /// <summary>
        /// 创建PLC参数副本，供配置保存和运行时安全切换使用。
        /// </summary>
        public PlcVariables Clone()
        {
            return new PlcVariables
            {
                Enabled = Enabled,
                IpAddress = IpAddress,
                Port = Port,
                Rack = Rack,
                Slot = Slot,
                ConnectTimeoutMilliseconds = ConnectTimeoutMilliseconds,
                PollIntervalMilliseconds = PollIntervalMilliseconds,
                ActiveValue = ActiveValue,
                WorkpieceAStartAddress = WorkpieceAStartAddress,
                WorkpieceAEndAddress = WorkpieceAEndAddress,
                WorkpieceBStartAddress = WorkpieceBStartAddress,
                WorkpieceBEndAddress = WorkpieceBEndAddress,
                ReservedSignal1Address = ReservedSignal1Address,
                ReservedSignal2Address = ReservedSignal2Address
            };
        }

        /// <summary>
        /// 在属性树中显示当前PLC连接摘要。
        /// </summary>
        public override string ToString()
        {
            return Enabled ? string.Format("S7-1500 / {0}:{1}", IpAddress, Port) : "未启用";
        }
    }
}
