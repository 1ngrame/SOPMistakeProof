using System.ComponentModel;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 保存 PLC 通讯参数和信号表中的可配置变量地址。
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

        /// <summary>PLC 下发车型编码的起始地址。</summary>
        [Category("公共输入变量"), DisplayName("车型型号地址")]
        [Description("HSL Siemens字节地址，例如DB500.0，对应TIA地址DB500.DBB0。")]
        public string CarModelAddress { get; set; } = "DB500.0";

        /// <summary>PLC 下发当前车型铆钉总数的地址。</summary>
        [Category("公共输入变量"), DisplayName("铆钉总数地址")]
        [Description("HSL Siemens字地址，例如DB500.24，对应TIA地址DB500.DBW24。")]
        public string RivetTotalAddress { get; set; } = "DB500.24";

        /// <summary>当前 PLC 控制工件的整件开始信号地址。</summary>
        [Category("动作输入变量"), DisplayName("整件开始地址")]
        [Description("HSL Siemens布尔地址，例如DB500.22.0，对应TIA地址DB500.DBX22.0。")]
        public string StartWorkAddress { get; set; } = "DB500.22.0";

        /// <summary>当前 PLC 控制工件的整件结束信号地址。</summary>
        [Category("动作输入变量"), DisplayName("整件结束地址")]
        public string EndWorkAddress { get; set; } = "DB500.22.1";

        /// <summary>当前 PLC 控制枪1的铆钉序号地址。</summary>
        [Category("动作输入变量"), DisplayName("枪1当前铆钉序号地址")]
        public string GunRivetIndexAddress { get; set; } = "DB500.26";

        /// <summary>当前 PLC 控制枪1的动作状态地址。</summary>
        [Category("动作输入变量"), DisplayName("枪1状态地址")]
        public string GunStateAddress { get; set; } = "DB500.28";

        /// <summary>当前 PLC 控制枪2的铆钉序号地址。</summary>
        [Category("动作输入变量"), DisplayName("枪2当前铆钉序号地址")]
        [Description("HSL Siemens字地址，例如DB500.30，对应TIA地址DB500.DBW30。")]
        public string Gun2RivetIndexAddress { get; set; } = "DB500.30";

        /// <summary>当前 PLC 控制枪2的动作状态地址。</summary>
        [Category("动作输入变量"), DisplayName("枪2状态地址")]
        [Description("HSL Siemens字节地址，例如DB500.32，对应TIA地址DB500.DBB32。")]
        public string Gun2StateAddress { get; set; } = "DB500.32";

        /// <summary>视觉 PC 写入当前工件整件结果码的地址。</summary>
        [Category("视觉输出变量"), DisplayName("整件结果码地址")]
        public string CycleResultCodeAddress { get; set; } = "DB500.50";

        /// <summary>视觉 PC 写入当前工件结果有效状态的地址。</summary>
        [Category("视觉输出变量"), DisplayName("结果有效地址")]
        public string ResultValidAddress { get; set; } = "DB500.51.0";

        /// <summary>视觉 PC 写入当前工件视觉就绪状态的地址。</summary>
        [Category("视觉输出变量"), DisplayName("视觉就绪地址")]
        public string VisionReadyAddress { get; set; } = "DB500.51.1";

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
                CarModelAddress = CarModelAddress,
                RivetTotalAddress = RivetTotalAddress,
                StartWorkAddress = StartWorkAddress,
                EndWorkAddress = EndWorkAddress,
                GunRivetIndexAddress = GunRivetIndexAddress,
                GunStateAddress = GunStateAddress,
                Gun2RivetIndexAddress = Gun2RivetIndexAddress,
                Gun2StateAddress = Gun2StateAddress,
                CycleResultCodeAddress = CycleResultCodeAddress,
                ResultValidAddress = ResultValidAddress,
                VisionReadyAddress = VisionReadyAddress,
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
