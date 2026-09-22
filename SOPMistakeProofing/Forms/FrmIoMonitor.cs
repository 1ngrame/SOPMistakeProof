using System;
using System.Drawing;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Plc;

namespace SOPMistakeProofing.Forms
{
    /// <summary>只读显示两个 PLC 的布尔量快照；通讯由独立服务执行，界面定时刷新。</summary>
    public partial class FrmIoMonitor : Form
    {
        private static readonly Color TrueColor = Color.FromArgb(28, 126, 75);
        private static readonly Color FalseColor = Color.FromArgb(70, 80, 89);
        private static readonly Color UnknownColor = Color.FromArgb(128, 92, 29);
        private static readonly string[] DefaultMeanings =
        {
            "输入 · 整件开始", "输入 · 整件结束", "输入 · 枪1动作状态",
            "输入 · 枪2动作状态", "输入 · 枪3动作状态", "输出 · 结果有效",
            "输出 · 视觉就绪", "预留布尔量1", "预留布尔量2"
        };

        private readonly Func<PlcVariables[]> _configurationProvider;
        private PlcIoMonitorService _monitorService;
        private bool _monitorStopped;

        /// <summary>创建设计器可打开的窗体，运行时未提供参数源则不启动通讯。</summary>
        public FrmIoMonitor()
        {
            InitializeComponent();
        }

        /// <summary>接收最新 PLC 参数的提供函数；显示窗体后开始只读监控。</summary>
        public FrmIoMonitor(Func<PlcVariables[]> configurationProvider) : this()
        {
            _configurationProvider = configurationProvider ?? throw new ArgumentNullException(nameof(configurationProvider));
        }

        /// <summary>首次显示时启动通讯服务及界面刷新计时器，不在设计器构造期间连接 PLC。</summary>
        private void FrmIoMonitor_Shown(object sender, EventArgs e)
        {
            if (_configurationProvider == null || _monitorStopped)
                return;

            _monitorService = new PlcIoMonitorService();
            RefreshMonitor();
            refreshTimer.Start();
        }

        /// <summary>从后台服务取快照，界面线程仅更新显示，不执行 PLC 读写。</summary>
        private void refreshTimer_Tick(object sender, EventArgs e)
        {
            RefreshMonitor();
        }

        /// <summary>同步最新配置并刷新两通道；参数获取异常时清除旧灯色，避免误显示有效信号。</summary>
        private void RefreshMonitor()
        {
            if (_monitorStopped || _monitorService == null)
                return;

            try
            {
                PlcVariables[] configurations = _configurationProvider();
                _monitorService.UpdateConfiguration(
                    configurations != null && configurations.Length > 0 ? configurations[0] : null,
                    configurations != null && configurations.Length > 1 ? configurations[1] : null);
                ApplySnapshots(_monitorService.GetSnapshot(1), _monitorService.GetSnapshot(2));
            }
            catch (Exception exception)
            {
                ApplySnapshots(null, null);
                lblPlc1Status.Text = "监控异常：" + exception.Message;
                lblPlc2Status.Text = "监控异常：" + exception.Message;
                signalToolTip.SetToolTip(lblPlc1Status, lblPlc1Status.Text);
                signalToolTip.SetToolTip(lblPlc2Status, lblPlc2Status.Text);
            }
        }

        /// <summary>将两个只读快照应用到真实控件；允许用合成快照验证颜色及布局。</summary>
        public void ApplySnapshots(PlcIoMonitorSnapshot first, PlcIoMonitorSnapshot second)
        {
            ApplyChannelSnapshot(first, "PLC1", lblPlc1Title, lblPlc1Connection, lblPlc1Status,
                new[] { lblPlc1Signal1, lblPlc1Signal2, lblPlc1Signal3, lblPlc1Signal4, lblPlc1Signal5,
                    lblPlc1Signal6, lblPlc1Signal7, lblPlc1Signal8, lblPlc1Signal9 });
            ApplyChannelSnapshot(second, "PLC2", lblPlc2Title, lblPlc2Connection, lblPlc2Status,
                new[] { lblPlc2Signal1, lblPlc2Signal2, lblPlc2Signal3, lblPlc2Signal4, lblPlc2Signal5,
                    lblPlc2Signal6, lblPlc2Signal7, lblPlc2Signal8, lblPlc2Signal9 });
        }

        /// <summary>显示通道连接、采样时间和九个布尔量；未知或失败不会显示为 FALSE。</summary>
        private void ApplyChannelSnapshot(PlcIoMonitorSnapshot snapshot, string fallbackName,
            Label title, Label connection, Label status, Label[] cards)
        {
            title.Text = string.IsNullOrWhiteSpace(snapshot?.Name) ? fallbackName : snapshot.Name;
            string address = string.IsNullOrWhiteSpace(snapshot?.IpAddress) ? "未配置" : snapshot.IpAddress;
            connection.Text = "IP：" + address + "    轮询：" +
                (snapshot == null ? "—" : snapshot.PollIntervalMilliseconds + " ms");
            status.Text = (snapshot?.Status ?? "等待监控") + "    最近采样：" +
                (snapshot?.SampledAt?.ToLocalTime().ToString("HH:mm:ss.fff") ?? "尚未采样");
            signalToolTip.SetToolTip(connection, connection.Text);
            signalToolTip.SetToolTip(status, status.Text);

            for (int index = 0; index < cards.Length; index++)
            {
                PlcIoSignalSnapshot signal = snapshot?.Signals != null && index < snapshot.Signals.Count
                    ? snapshot.Signals[index] : null;
                string meaning = string.IsNullOrWhiteSpace(signal?.Meaning) ? DefaultMeanings[index] : signal.Meaning;
                string signalAddress = string.IsNullOrWhiteSpace(signal?.Address) ? "地址未配置" : signal.Address;
                bool hasError = !string.IsNullOrWhiteSpace(signal?.Error);
                string state = signal == null ? "等待采样"
                    : string.IsNullOrWhiteSpace(signal.Address) ? "未配置"
                    : hasError ? GetUnknownState(signal.Error)
                    : signal.Value.HasValue ? (signal.Value.Value ? "TRUE" : "FALSE") : "未知 / 等待采样";
                Color color = signal != null && !string.IsNullOrWhiteSpace(signal.Address) && !hasError && signal.Value.HasValue
                    ? (signal.Value.Value ? TrueColor : FalseColor) : UnknownColor;
                string text = meaning + Environment.NewLine + signalAddress + Environment.NewLine + state;
                if (cards[index].Text != text)
                    cards[index].Text = text;
                if (cards[index].BackColor != color)
                    cards[index].BackColor = color;
                signalToolTip.SetToolTip(cards[index], text + (hasError ? Environment.NewLine + signal.Error : string.Empty));
            }
        }

        /// <summary>保留未启用、等待、过期等状态，仅缩短通讯错误详情以便卡片完整显示。</summary>
        private static string GetUnknownState(string error)
        {
            if (error.Contains("读取失败"))
                return "读取失败";
            if (error.Contains("连接失败"))
                return "连接失败";
            return error;
        }

        /// <summary>关闭时结束界面计时与后台读连接，避免隐藏窗口继续占用通讯资源。</summary>
        private void FrmIoMonitor_FormClosed(object sender, FormClosedEventArgs e)
        {
            StopMonitoring();
        }

        /// <summary>幂等释放监控资源，同时覆盖直接 Dispose 而未触发 FormClosed 的路径。</summary>
        private void StopMonitoring()
        {
            if (_monitorStopped)
                return;

            _monitorStopped = true;
            refreshTimer?.Stop();
            _monitorService?.Dispose();
            _monitorService = null;
        }
    }
}
