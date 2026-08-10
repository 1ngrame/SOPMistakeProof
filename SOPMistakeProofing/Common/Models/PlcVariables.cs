namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 保存 PLC 通讯参数和整件周期信号地址；现场协议确认后可直接补全这些配置。
    /// </summary>
    public sealed class PlcVariables
    {
        /// <summary>是否启用 PLC 轮询；地址未确认前保持关闭。</summary>
        public bool Enabled { get; set; }

        /// <summary>PLC 的 IPv4 地址或主机名。</summary>
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>Modbus TCP 端口，默认使用 502。</summary>
        public int Port { get; set; } = 502;

        /// <summary>Modbus 从站号，默认使用 1。</summary>
        public byte Station { get; set; } = 1;

        /// <summary>信号轮询周期，单位为毫秒。</summary>
        public int PollIntervalMilliseconds { get; set; } = 200;

        /// <summary>信号被视为有效触发时的布尔值。</summary>
        public bool ActiveValue { get; set; } = true;

        /// <summary>工件 A 整件开始信号地址。</summary>
        public string WorkpieceAStartAddress { get; set; } = string.Empty;

        /// <summary>工件 A 整件结束信号地址。</summary>
        public string WorkpieceAEndAddress { get; set; } = string.Empty;

        /// <summary>工件 B 整件开始信号地址。</summary>
        public string WorkpieceBStartAddress { get; set; } = string.Empty;

        /// <summary>工件 B 整件结束信号地址。</summary>
        public string WorkpieceBEndAddress { get; set; } = string.Empty;

        /// <summary>预留布尔信号地址 1。</summary>
        public string ReservedSignal1Address { get; set; } = string.Empty;

        /// <summary>预留布尔信号地址 2。</summary>
        public string ReservedSignal2Address { get; set; } = string.Empty;
    }
}
