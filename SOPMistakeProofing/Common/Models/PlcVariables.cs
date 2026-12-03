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

        /// <summary>PLC 下发工件SN的起始地址；保留旧属性名以兼容已有项目配置。</summary>
        [Category("公共输入变量"), DisplayName("工件SN地址")]
        [Description("Siemens String工件SN，最多35字节正文，加2字节长度头；例如DB500.0，对应TIA地址DB500.DBB0。")]
        public string CarModelAddress { get; set; } = "DB500.0";

        /// <summary>PLC 下发当前车型铆钉总数的地址。</summary>
        [Category("公共输入变量"), DisplayName("铆钉总数地址")]
        [Description("UInt（2字节），整件开始时读取；例如DB500.258，对应TIA地址DB500.DBW258。")]
        public string RivetTotalAddress { get; set; } = "DB500.258";

        /// <summary>当前 PLC 控制工件的整件开始信号地址。</summary>
        [Category("动作输入变量"), DisplayName("整件开始地址")]
        [Description("HSL Siemens布尔地址，例如DB500.256.0，对应TIA地址DB500.DBX256.0。")]
        public string StartWorkAddress { get; set; } = "DB500.256.0";

        /// <summary>当前 PLC 控制工件的整件结束信号地址。</summary>
        [Category("动作输入变量"), DisplayName("整件结束地址")]
        public string EndWorkAddress { get; set; } = "DB500.256.1";

        /// <summary>当前 PLC 控制枪1的铆钉序号地址。</summary>
        [Category("动作输入变量"), DisplayName("枪1当前铆钉序号地址")]
        [Description("UInt（2字节），首次及变化时记录读取值；例如DB500.260，对应TIA地址DB500.DBW260。")]
        public string GunRivetIndexAddress { get; set; } = "DB500.260";

        /// <summary>当前 PLC 控制枪1的单次拉铆状态：False表示开始，True表示完成。</summary>
        [Category("动作输入变量"), DisplayName("枪1状态地址")]
        [Description("Bool单次拉铆状态：False表示单次拉铆开始，True表示单次拉铆完成；需填写位地址，例如DB500.272.0。")]
        public string GunStateAddress { get; set; } = "DB500.272.0";

        /// <summary>当前 PLC 控制枪2的铆钉序号地址。</summary>
        [Category("动作输入变量"), DisplayName("枪2当前铆钉序号地址")]
        [Description("UInt（2字节），首次及变化时记录读取值；例如DB500.262，对应TIA地址DB500.DBW262。")]
        public string Gun2RivetIndexAddress { get; set; } = "DB500.262";

        /// <summary>当前 PLC 控制枪2的单次拉铆状态：False表示开始，True表示完成。</summary>
        [Category("动作输入变量"), DisplayName("枪2状态地址")]
        [Description("Bool单次拉铆状态：False表示单次拉铆开始，True表示单次拉铆完成；需填写位地址，例如DB500.272.1。")]
        public string Gun2StateAddress { get; set; } = "DB500.272.1";

        /// <summary>当前 PLC 控制枪3的UInt铆钉序号地址。</summary>
        [Category("动作输入变量"), DisplayName("枪3当前铆钉序号地址")]
        [Description("UInt（2字节）铆钉序号，例如DB500.264，对应TIA地址DB500.DBW264。")]
        public string Gun3RivetIndexAddress { get; set; } = "DB500.264";

        /// <summary>当前 PLC 控制枪3的单次拉铆状态：False表示开始，True表示完成。</summary>
        [Category("动作输入变量"), DisplayName("枪3状态地址")]
        [Description("Bool单次拉铆状态：False表示单次拉铆开始，True表示单次拉铆完成；需填写位地址，例如DB500.272.2。")]
        public string Gun3StateAddress { get; set; } = "DB500.272.2";

        /// <summary>PLC根据枪1拉力曲线给出的UInt拉铆判定结果地址，1为OK，2为NG。</summary>
        [Category("动作输入变量"), DisplayName("枪1拉铆判定结果地址")]
        [Description("UInt（2字节），PLC根据拉力曲线判定：1=OK，2=NG；TIA偏移266.0，对应DB500.DBW266，HSL填写DB500.266。")]
        public string GunRivetResultAddress { get; set; } = "DB500.266";

        /// <summary>PLC根据枪2拉力曲线给出的UInt拉铆判定结果地址，1为OK，2为NG。</summary>
        [Category("动作输入变量"), DisplayName("枪2拉铆判定结果地址")]
        [Description("UInt（2字节），PLC根据拉力曲线判定：1=OK，2=NG；TIA偏移268.0，对应DB500.DBW268，HSL填写DB500.268。")]
        public string Gun2RivetResultAddress { get; set; } = "DB500.268";

        /// <summary>PLC根据枪3拉力曲线给出的UInt拉铆判定结果地址，1为OK，2为NG。</summary>
        [Category("动作输入变量"), DisplayName("枪3拉铆判定结果地址")]
        [Description("UInt（2字节），PLC根据拉力曲线判定：1=OK，2=NG；TIA偏移270.0，对应DB500.DBW270，HSL填写DB500.270。")]
        public string Gun3RivetResultAddress { get; set; } = "DB500.270";

        /// <summary>视觉 PC 写入当前工件整件结果码的地址。</summary>
        [Category("视觉输出变量"), DisplayName("整件结果码地址")]
        [Description("单字节结果码：检测OK写1，NG或检测异常写2。例如DB500.274，对应TIA地址DB500.DBB274。")]
        public string CycleResultCodeAddress { get; set; } = "DB500.274";

        /// <summary>视觉 PC 写入当前工件结果有效状态的地址。</summary>
        [Category("视觉输出变量"), DisplayName("结果有效地址")]
        [Description("Bool，整件结果码写入成功后写True，下一件开始被接受后写False。")]
        public string ResultValidAddress { get; set; } = "DB500.275.0";

        /// <summary>视觉 PC 写入当前工件视觉就绪状态的地址。</summary>
        [Category("视觉输出变量"), DisplayName("视觉就绪地址")]
        [Description("Bool，整件结果码及结果有效写入成功后写True，下一件开始被接受后写False。")]
        public string VisionReadyAddress { get; set; } = "DB500.275.1";

        /// <summary>视觉 PC 周期写入所属相机组及AIDT健康状态的心跳地址。</summary>
        [Category("视觉输出变量"), DisplayName("软件心跳地址")]
        [Description("Bool，视觉服务健康时每秒交替写True/False，相机掉线或AIDT异常时停止写入，恢复后继续交替；异常断电时无法保证清零。")]
        public string HeartbeatAddress { get; set; } = "DB500.275.2";

        /// <summary>视觉 PC 写入软件运行状态的地址，不代表相机或算法健康。</summary>
        [Category("视觉输出变量"), DisplayName("软件在线地址")]
        [Description("Bool，软件连接PLC成功后写True，正常关闭时写False；不代表相机或算法健康，异常断电时无法保证清零。")]
        public string SoftwareOnlineAddress { get; set; } = "DB500.275.3";

        /// <summary>预留布尔信号地址 1。</summary>
        [Category("预留变量"), DisplayName("预留布尔地址1")]
        public string ReservedSignal1Address { get; set; } = string.Empty;

        /// <summary>预留布尔信号地址 2。</summary>
        [Category("预留变量"), DisplayName("预留布尔地址2")]
        public string ReservedSignal2Address { get; set; } = string.Empty;

        /// <summary>将旧信号表的默认地址迁移到现场DB500布局；自定义地址和空地址保持不变。</summary>
        public void MigrateLegacyAddresses()
        {
            RivetTotalAddress = MigrateLegacyAddress(RivetTotalAddress, "DB500.24", "DB500.258");
            StartWorkAddress = MigrateLegacyAddress(StartWorkAddress, "DB500.22.0", "DB500.256.0");
            EndWorkAddress = MigrateLegacyAddress(EndWorkAddress, "DB500.22.1", "DB500.256.1");
            GunRivetIndexAddress = MigrateLegacyAddress(GunRivetIndexAddress, "DB500.26", "DB500.260");
            GunStateAddress = MigrateLegacyAddress(GunStateAddress, "DB500.28", "DB500.266.0");
            Gun2RivetIndexAddress = MigrateLegacyAddress(Gun2RivetIndexAddress, "DB500.30", "DB500.262");
            Gun2StateAddress = MigrateLegacyAddress(Gun2StateAddress, "DB500.32", "DB500.266.1");
            GunStateAddress = MigrateLegacyAddress(GunStateAddress, "DB500.266.0", "DB500.272.0");
            Gun2StateAddress = MigrateLegacyAddress(Gun2StateAddress, "DB500.266.1", "DB500.272.1");
            Gun3StateAddress = MigrateLegacyAddress(Gun3StateAddress, "DB500.266.2", "DB500.272.2");
            GunRivetResultAddress = MigrateLegacyAddress(GunRivetResultAddress, "DB500.264", "DB500.266");
            Gun2RivetResultAddress = MigrateLegacyAddress(Gun2RivetResultAddress, "DB500.266", "DB500.268");
            Gun3RivetResultAddress = MigrateLegacyAddress(Gun3RivetResultAddress, "DB500.268", "DB500.270");
            CycleResultCodeAddress = MigrateLegacyAddress(CycleResultCodeAddress, "DB500.50", "DB500.268");
            ResultValidAddress = MigrateLegacyAddress(ResultValidAddress, "DB500.51.0", "DB500.269.0");
            VisionReadyAddress = MigrateLegacyAddress(VisionReadyAddress, "DB500.51.1", "DB500.269.1");
            CycleResultCodeAddress = MigrateLegacyAddress(CycleResultCodeAddress, "DB500.268", "DB500.274");
            ResultValidAddress = MigrateLegacyAddress(ResultValidAddress, "DB500.269.0", "DB500.275.0");
            VisionReadyAddress = MigrateLegacyAddress(VisionReadyAddress, "DB500.269.1", "DB500.275.1");
        }

        /// <summary>仅替换匹配的历史默认值，防止迁移覆盖现场自定义地址。</summary>
        private static string MigrateLegacyAddress(string address, string legacyAddress, string currentAddress)
        {
            return string.Equals(address?.Trim(), legacyAddress, System.StringComparison.OrdinalIgnoreCase)
                ? currentAddress
                : address;
        }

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
                Gun3RivetIndexAddress = Gun3RivetIndexAddress,
                Gun3StateAddress = Gun3StateAddress,
                GunRivetResultAddress = GunRivetResultAddress,
                Gun2RivetResultAddress = Gun2RivetResultAddress,
                Gun3RivetResultAddress = Gun3RivetResultAddress,
                CycleResultCodeAddress = CycleResultCodeAddress,
                ResultValidAddress = ResultValidAddress,
                VisionReadyAddress = VisionReadyAddress,
                HeartbeatAddress = HeartbeatAddress,
                SoftwareOnlineAddress = SoftwareOnlineAddress,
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
