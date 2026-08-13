using System.ComponentModel;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 区分连接现场设备的在线模式与使用本地视频的离线模式。
    /// </summary>
    public enum SoftwareRunMode
    {
        Online = 0,
        Offline = 1
    }

    /// <summary>
    /// 保存项目默认运行模式，主界面切换后会随当前项目持久化。
    /// </summary>
    public sealed class RuntimeModeConfig
    {
        [Category("运行模式")]
        [DisplayName("默认模式")]
        [Description("在线模式连接真实相机和PLC；离线模式使用本地视频且不连接PLC。")]
        public SoftwareRunMode Mode { get; set; } = SoftwareRunMode.Online;

        /// <summary>
        /// 创建运行模式配置副本，避免参数窗口直接修改运行中的对象。
        /// </summary>
        public RuntimeModeConfig Clone()
        {
            return new RuntimeModeConfig { Mode = Mode };
        }

        /// <summary>
        /// 在属性树中显示中文模式摘要。
        /// </summary>
        public override string ToString()
        {
            return Mode == SoftwareRunMode.Online ? "在线模式" : "离线模式";
        }
    }
}
