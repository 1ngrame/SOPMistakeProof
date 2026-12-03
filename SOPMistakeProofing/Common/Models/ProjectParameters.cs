using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.IO;
using SOPMistakeProofing.Common.Controls;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 项目参数模型。
    /// 统一承载当前项目的生产配置、相机配置以及 SOP 动作列表。
    /// </summary>
    public class ProjectParameters
    {
        public ProjectParameters()
        {
            PlcVariables = new PlcVariables();
            Plc2Variables = new PlcVariables();
            ProductionConfig = new ProductionConfig();
            CameraConfig = new HikCameraParameterInfo();
            Camera2DeviceConfig = CameraConfig.Clone();
            Camera1Config = new CameraTuningParameters();
            Camera2Config = new CameraTuningParameters();
            Cameras = new List<CameraSlotDefinition>();
            WorkpieceSlots = new List<WorkpieceSlotDefinition>();
            SopActions = new List<SopActionItem>();
        }

        /// <summary>
        /// 第一套 Siemens S7-1500 通讯参数与通用动作变量地址。
        /// </summary>
        public PlcVariables PlcVariables { get; set; }

        /// <summary>
        /// 第二套 Siemens S7-1500 通讯参数与通用动作变量地址。
        /// </summary>
        public PlcVariables Plc2Variables { get; set; }

        /// <summary>
        /// 生产配置。
        /// </summary>
        public ProductionConfig ProductionConfig { get; set; }

        /// <summary>
        /// 相机配置。
        /// </summary>
        public HikCameraParameterInfo CameraConfig { get; set; }

        /// <summary>
        /// 相机2的网络连接和实时预览配置，默认值与相机1一致。
        /// </summary>
        public HikCameraParameterInfo Camera2DeviceConfig { get; set; }

        public CameraTuningParameters Camera1Config { get; set; }

        public CameraTuningParameters Camera2Config { get; set; }

        /// <summary>
        /// 保存当前项目启用的2路或4路相机，以及相机与工件位的绑定关系。
        /// </summary>
        public List<CameraSlotDefinition> Cameras { get; set; }

        /// <summary>
        /// 保存工件A、B的独立执行配置；两个实例共享同一套SOP模板。
        /// </summary>
        public List<WorkpieceSlotDefinition> WorkpieceSlots { get; set; }

        /// <summary>
        /// 当前项目的 SOP 动作集合。
        /// </summary>
        public List<SopActionItem> SopActions { get; set; }

        public ProjectParameters Clone()
        {
            return new ProjectParameters
            {
                PlcVariables = PlcVariables == null ? new PlcVariables() : PlcVariables.Clone(),
                Plc2Variables = Plc2Variables == null ? new PlcVariables() : Plc2Variables.Clone(),
                ProductionConfig = ProductionConfig == null ? new ProductionConfig() : ProductionConfig.Clone(),
                CameraConfig = CameraConfig == null ? new HikCameraParameterInfo() : CameraConfig.Clone(),
                Camera2DeviceConfig = Camera2DeviceConfig == null
                    ? (CameraConfig == null ? new HikCameraParameterInfo() : CameraConfig.Clone())
                    : Camera2DeviceConfig.Clone(),
                Camera1Config = Camera1Config == null ? new CameraTuningParameters() : Camera1Config.Clone(),
                Camera2Config = Camera2Config == null ? new CameraTuningParameters() : Camera2Config.Clone(),
                Cameras = Cameras == null
                    ? new List<CameraSlotDefinition>()
                    : Cameras.ConvertAll(item => item == null ? new CameraSlotDefinition() : item.Clone()),
                WorkpieceSlots = WorkpieceSlots == null
                    ? new List<WorkpieceSlotDefinition>()
                    : WorkpieceSlots.ConvertAll(item => item == null ? new WorkpieceSlotDefinition() : item.Clone()),
                SopActions = SopActions == null ? new List<SopActionItem>() : SopActions.ConvertAll(item => item.Clone())
            };
        }
    }

    /// <summary>
    /// 定义一台相机的连接参数、工件归属、视角角色和工件定位参数。
    /// </summary>
    public class CameraSlotDefinition
    {
        /// <summary>
        /// 创建默认的CAM1主视角配置。
        /// </summary>
        public CameraSlotDefinition()
        {
            CameraId = "CAM1";
            DisplayName = "相机1";
            WorkpieceSlotId = "A";
            ViewRole = CameraViewRole.Primary;
            Device = new HikCameraParameterInfo();
            Tuning = new CameraTuningParameters();
            Localization = new WorkpieceLocalizationDefinition();
        }

        [Category("基础配置"), DisplayName("启用")]
        public bool Enabled { get; set; } = true;

        [Category("基础配置"), DisplayName("相机编号")]
        public string CameraId { get; set; }

        [Category("基础配置"), DisplayName("显示名称")]
        public string DisplayName { get; set; }

        [Category("工件绑定"), DisplayName("工件位")]
        public string WorkpieceSlotId { get; set; }

        [Category("工件绑定"), DisplayName("视角角色")]
        public CameraViewRole ViewRole { get; set; }

        [Category("检测工作区域"), DisplayName("工作区域最小X")]
        [Description("只保留检测点X坐标大于等于该值的目标；设为0表示不限制左边界。")]
        public int WorkAreaMinimumX { get; set; }

        [Category("检测工作区域"), DisplayName("工作区域最大X")]
        [Description("只保留检测点X坐标小于等于该值的目标；设为0表示不限制右边界。")]
        public int WorkAreaMaximumX { get; set; }

        [Category("设备连接"), DisplayName("连接参数")]
        [TypeConverter(typeof(ExpandableObjectConverter))]
        public HikCameraParameterInfo Device { get; set; }

        [Category("设备连接"), DisplayName("采集参数")]
        [Browsable(false)]
        [TypeConverter(typeof(ExpandableObjectConverter))]
        public CameraTuningParameters Tuning { get; set; }

        [Browsable(false)]
        [TypeConverter(typeof(ExpandableObjectConverter))]
        public WorkpieceLocalizationDefinition Localization { get; set; }

        /// <summary>
        /// 当前相机在SOP孔位编辑器中共用的参考图路径。
        /// </summary>
        [Browsable(false)]
        public string SopReferenceImagePath { get; set; }

        /// <summary>
        /// 创建相机槽位配置的深拷贝，避免编辑窗口直接修改运行中的项目对象。
        /// </summary>
        public CameraSlotDefinition Clone()
        {
            return new CameraSlotDefinition
            {
                Enabled = Enabled,
                CameraId = CameraId,
                DisplayName = DisplayName,
                WorkpieceSlotId = WorkpieceSlotId,
                ViewRole = ViewRole,
                WorkAreaMinimumX = WorkAreaMinimumX,
                WorkAreaMaximumX = WorkAreaMaximumX,
                Device = Device == null ? new HikCameraParameterInfo() : Device.Clone(),
                Tuning = Tuning == null ? new CameraTuningParameters() : Tuning.Clone(),
                Localization = Localization == null ? new WorkpieceLocalizationDefinition() : Localization.Clone(),
                SopReferenceImagePath = SopReferenceImagePath
            };
        }

        /// <summary>
        /// 在属性窗口中显示相机编号和工件归属。
        /// </summary>
        public override string ToString()
        {
            return string.Format("{0} / 工件{1}", CameraId, WorkpieceSlotId);
        }
    }

    /// <summary>
    /// 定义工件位使用四角点动态映射，还是直接使用项目中保存的固定ROI坐标。
    /// </summary>
    public enum WorkpiecePositioningMode
    {
        四角点动态定位 = 0,
        固定坐标定位 = 1
    }

    /// <summary>
    /// 定义一个工件执行实例及其独立拉铆枪信号来源。
    /// </summary>
    public class WorkpieceSlotDefinition
    {
        /// <summary>
        /// 创建默认的工件A及其独立拉铆枪配置。
        /// </summary>
        public WorkpieceSlotDefinition()
        {
            SlotId = "A";
            DisplayName = "工件A";
            ToolId = "GUN-A";
            CameraIds = new List<string>();
        }

        [Category("基础配置"), DisplayName("启用")]
        public bool Enabled { get; set; } = true;

        [Category("基础配置"), DisplayName("工件位编号")]
        public string SlotId { get; set; }

        [Category("基础配置"), DisplayName("显示名称")]
        public string DisplayName { get; set; }

        [Category("工具信号"), DisplayName("拉铆枪编号")]
        public string ToolId { get; set; }

        [Category("工具信号"), DisplayName("拉铆枪数量")]
        [Description("当前工位使用的物理枪数量，只允许2或3把；枪号与顺序通路独立，同一工位每孔只能归属一把枪。")]
        public int GunCount { get; set; } = 2;

        [Category("相机绑定"), DisplayName("相机编号")]
        public List<string> CameraIds { get; set; }

        [Category("定位策略"), DisplayName("定位模式")]
        [Description("四角点动态定位会按当前画面角点映射ROI；固定坐标定位直接使用已保存的相机ROI，角点仅作为无PLC时的自动开始和离开信号。")]
        public WorkpiecePositioningMode PositioningMode { get; set; } = WorkpiecePositioningMode.四角点动态定位;

        [Category("安全策略"), DisplayName("相机断线停止工件")]
        public bool StopWhenAnyCameraOffline { get; set; } = true;

        /// <summary>
        /// 创建工件槽位配置的深拷贝，使A、B运行状态互不影响。
        /// </summary>
        public WorkpieceSlotDefinition Clone()
        {
            return new WorkpieceSlotDefinition
            {
                Enabled = Enabled,
                SlotId = SlotId,
                DisplayName = DisplayName,
                ToolId = ToolId,
                GunCount = GunCount,
                CameraIds = CameraIds == null ? new List<string>() : new List<string>(CameraIds),
                PositioningMode = PositioningMode,
                StopWhenAnyCameraOffline = StopWhenAnyCameraOffline
            };
        }

        /// <summary>
        /// 在属性窗口中显示工件位名称。
        /// </summary>
        public override string ToString()
        {
            return DisplayName ?? SlotId ?? string.Empty;
        }
    }

    /// <summary>
    /// 区分同一工件的主视角与补盲视角。
    /// </summary>
    public enum CameraViewRole
    {
        Primary = 0,
        BlindSpot = 1
    }

    /// <summary>
    /// 配置基于工件边缘角点的二维平移定位参数。
    /// </summary>
    public class WorkpieceLocalizationDefinition
    {
        /// <summary>
        /// 创建未启用的边缘角点定位配置。
        /// </summary>
        public WorkpieceLocalizationDefinition()
        {
            ReferenceCorners = new List<ImagePointDefinition>();
        }

        [Category("定位开关"), DisplayName("启用动态定位")]
        public bool Enabled { get; set; }

        [Category("搜索范围"), DisplayName("搜索半径(px)")]
        public int SearchRadiusPixels { get; set; } = 160;

        [Category("定位校验"), DisplayName("最少有效角点")]
        public int MinimumValidCorners { get; set; } = 2;

        [Category("定位校验"), DisplayName("最大角点残差(px)")]
        public double MaximumCornerResidualPixels { get; set; } = 12D;

        [Category("定位校验"), DisplayName("最小角点响应")]
        public double MinimumCornerScore { get; set; } = 1200D;

        [Category("参考坐标"), DisplayName("参考角点")]
        public List<ImagePointDefinition> ReferenceCorners { get; set; }

        /// <summary>
        /// 创建定位参数深拷贝，保留每台相机独立的参考角点。
        /// </summary>
        public WorkpieceLocalizationDefinition Clone()
        {
            return new WorkpieceLocalizationDefinition
            {
                Enabled = Enabled,
                SearchRadiusPixels = SearchRadiusPixels,
                MinimumValidCorners = MinimumValidCorners,
                MaximumCornerResidualPixels = MaximumCornerResidualPixels,
                MinimumCornerScore = MinimumCornerScore,
                ReferenceCorners = ReferenceCorners == null
                    ? new List<ImagePointDefinition>()
                    : ReferenceCorners.ConvertAll(item => item == null ? new ImagePointDefinition() : item.Clone())
            };
        }

        /// <summary>
        /// 在属性窗口中显示当前定位模式和参考角点数量。
        /// </summary>
        public override string ToString()
        {
            return Enabled ? string.Format("启用 / {0}个角点", ReferenceCorners == null ? 0 : ReferenceCorners.Count) : "未启用";
        }
    }

    /// <summary>
    /// 保存参考图像中的一个工件角点坐标。
    /// </summary>
    public class ImagePointDefinition
    {
        public int X { get; set; }

        public int Y { get; set; }

        /// <summary>
        /// 创建角点坐标的副本。
        /// </summary>
        public ImagePointDefinition Clone()
        {
            return new ImagePointDefinition { X = X, Y = Y };
        }

        /// <summary>
        /// 在集合编辑器中显示易读坐标。
        /// </summary>
        public override string ToString()
        {
            return string.Format("({0}, {1})", X, Y);
        }
    }

    /// <summary>单台相机允许操作员修改的参数。</summary>
    public class CameraTuningParameters
    {
        [Category("采集参数")]
        [DisplayName("曝光时间 (μs)")]
        [Description("相机曝光时间，单位为微秒。")]
        public double ExposureTime { get; set; } = 10000D;

        [Category("采集参数")]
        [DisplayName("增益 (dB)")]
        [Description("相机模拟增益，单位为 dB。")]
        public double Gain { get; set; }

        public CameraTuningParameters Clone()
        {
            return new CameraTuningParameters { ExposureTime = ExposureTime, Gain = Gain };
        }
    }

    /// <summary>
    /// 生产配置模型。
    /// </summary>
    public class ProductionConfig
    {
        internal const string DefaultAidtRuntimePackageDirectory = @"E:\Project\SOPMistakeProofing\AIDT_SOP_windows-x86_64_portable-test-r92_30d"; // 旧项目缺少配置项时使用的兼容默认目录。

        public ProductionConfig()
        {
            SaveImageEnabled = true;
            SaveImageRetentionDays = 30;
            SaveImagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images");
            SaveVideoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media", "Recordings");
            AidtRuntimePackageDirectory = DefaultAidtRuntimePackageDirectory;
            DetectionSampleIntervalMilliseconds = 200;
            AutomaticWorkpieceCaptureEnabled = true;
            AutomaticPresenceCheckIntervalSeconds = 5;
            FixedCoordinateStartMinimumCornerCount = 3;
            DynamicPositioningMinimumCornerCount = 4;
            AutomaticDepartureConfirmationSeconds = 5;
            MaximumAutomaticRecordingMinutes = 4;
            HoleRoiRadiusPixels = 30;
            GlobalHoleMinimumStayMilliseconds = 800;
            DualCameraHoleMinimumStayMilliseconds = 400;
            WorkpieceBoundaryTolerancePixels = 50;
            CornerMinimumConfidence = 0.50D;
            GunDetectionMinimumConfidence = 0.50D;
            GunKeypointMinimumConfidence = 0.50D;
            RequireSopSequenceCheck = true;
            NearHoleGroupModeEnabled = false;
            NearHoleGroupMaximumCenterDistancePixels = 30;
        }

        [Category("检测参数")]
        [DisplayName("在线抽帧间隔(ms)")]
        [Description("在线模式下每台相机进入推理队列的最小时间间隔，建议使用200ms。")]
        public int DetectionSampleIntervalMilliseconds { get; set; }

        [Category("AIDT服务")]
        [DisplayName("AIDT运行包目录")]
        [Description("包含control\\sop_control.ps1的AIDT运行包根目录；修改保存后在下次软件启动时生效。")]
        [Editor(typeof(FolderPathEditor), typeof(UITypeEditor))]
        public string AidtRuntimePackageDirectory { get; set; }

        [Category("无PLC自动采集")]
        [DisplayName("启用自动到位录像")]
        [Description("在线模式且对应PLC关闭时，根据定位模式使用角点信号自动开始录像和SOP检测。")]
        public bool AutomaticWorkpieceCaptureEnabled { get; set; }

        [Category("无PLC自动采集")]
        [DisplayName("工件到位检测间隔(s)")]
        [Description("等待工件期间调用AIDT检测角点的间隔，默认5秒。")]
        public int AutomaticPresenceCheckIntervalSeconds { get; set; }

        [Category("无PLC自动采集")]
        [DisplayName("固定坐标开始最少角点")]
        [Description("固定坐标模式下，任意一台相机在SOP参考角点100px范围内同时检测到不少于该数量的有效角点时开始检测；角点只作为存在信号，不参与ROI透视变换，范围1到4。")]
        public int FixedCoordinateStartMinimumCornerCount { get; set; }

        [Category("动态定位")]
        [DisplayName("动态定位最少jd数量")]
        [Description("四点动态定位单台相机最少需要的jd数量，仅允许3或4，默认4。无PLC自动模式下任一相机定位成功即可开始，其他相机定位成功后加入；未定位相机不参与孔位判断。3点和4点定位相对参考姿态的旋转均不得超过正负45°。4点使用透视映射；仅3点时在允许角度内自动匹配并进行无缩放的旋转和平移定位，匹配歧义或误差过大时不定位。三点模式要求图像符合平面刚性运动；参考图仍须保存4点。")]
        public int DynamicPositioningMinimumCornerCount { get; set; }

        [Category("无PLC自动采集")]
        [DisplayName("工件离开确认时间(s)")]
        [Description("周期开始后，两台相机均未检测到有效角点并持续该时间，判定工件已经移走。")]
        public int AutomaticDepartureConfirmationSeconds { get; set; }

        [Category("无PLC自动采集")]
        [DisplayName("最长自动录制时间(min)")]
        [Description("自动周期超过该时长后强制结束并保存录像，默认4分钟。")]
        public int MaximumAutomaticRecordingMinutes { get; set; }

        [Category("检测参数")]
        [DisplayName("孔位ROI扩散像素")]
        [Description("新建孔位的默认扩散像素；在参数设置中修改并确认后，会以现有中心批量覆盖本项目全部孔位ROI。单孔例外请在SOP编辑界面修改。")]
        public int HoleRoiRadiusPixels { get; set; }

        [Category("SOP判定")]
        [DisplayName("全局最短停留时间(ms)")]
        [Description("修改并确认后统一覆盖当前配方全部孔位及相机视角的最短停留时间；单个孔位的例外值请在SOP编辑界面修改。")]
        public int GlobalHoleMinimumStayMilliseconds { get; set; }

        [Category("SOP判定")]
        [DisplayName("双相机同孔最短停留时间(ms)")]
        [Description("两个相机各自检测到同一孔位，且停留覆盖区间重叠达到该时长时判定完成；不会把两个相机的零散时间相加。")]
        public int DualCameraHoleMinimumStayMilliseconds { get; set; }

        [Category("检测过滤")]
        [DisplayName("工件边界外扩像素")]
        [Description("枪嘴关键点允许超出四角点工件边界的最大距离；超出扩展区域后不参与孔位和停留判断。")]
        public int WorkpieceBoundaryTolerancePixels { get; set; }

        [Category("检测过滤")]
        [DisplayName("角点最低置信度")]
        [Description("仅使用目标框和关键点置信度均达到该阈值的jd角点建立工件映射，范围0到1。")]
        public double CornerMinimumConfidence { get; set; }

        [Category("检测过滤")]
        [DisplayName("铆枪目标框最低置信度")]
        [Description("仅保留目标框置信度达到该阈值的铆枪检测，范围0到1。")]
        public double GunDetectionMinimumConfidence { get; set; }

        [Category("检测过滤")]
        [DisplayName("枪嘴关键点最低置信度")]
        [Description("仅保留关键点置信度达到该阈值的铆枪检测，范围0到1。")]
        public double GunKeypointMinimumConfidence { get; set; }

        [Category("SOP判定")]
        [DisplayName("校验SOP顺序")]
        [Description("开启时按每条通路的配置顺序判定；关闭时不限制顺序，只检查所有配置孔位是否完成。")]
        public bool RequireSopSequenceCheck { get; set; }

        [Category("SOP判定")]
        [DisplayName("启用拉力结果判定")]
        [Description("默认开启：PLC在线模式须本次拉力结果为OK才可完成孔位。关闭后不读取或等待拉力结果，仅按有效视觉、真实枪起止及原有顺序规则判定。保存后下一工件生效，A/B共用；旧项目缺少此项时保持开启。")]
        [DefaultValue(true)]
        public bool ForceResultValidationEnabled { get; set; } = true;

        [Category("SOP判定")]
        [DisplayName("立即NG反馈")]
        [Description("默认关闭：收到PLC工件结束信号后返回整件结果。开启：确认漏孔、顺序错误或已启用的拉力NG后立即向PLC返回NG，其余孔位继续判定直到工件结束，最终结果保持NG。保存后下一工件生效，A/B共用；顺序错误仅在启用SOP顺序检查时判定。")]
        public bool ImmediateMissingHoleNgEnabled { get; set; } = false;

        [Category("SOP判定")]
        [DisplayName("启用近孔组合模式")]
        [Description("开启后，在线检测将同一工位、同一把枪、同一通路内顺序相邻且中心距不大于设定值的孔位组成近孔组；命中组内任一孔ROI时优先绑定组内当前期望孔，每次独立PLC拉铆须真实起止及已使能的拉力条件合格才完成一孔，NG不推进。组区域为成员ROI并集，不扩展间隙；不能区分组内真实漏拉、重复拉铆及错序。下一工件生效；离线仍按独立停留分配。")]
        public bool NearHoleGroupModeEnabled { get; set; }

        [Category("SOP判定")]
        [DisplayName("近孔组合最大中心距(px)")]
        [Description("同一通路内顺序相邻孔位在任一共同相机视角下小于等于该中心距时，自动归入同一近孔组合。")]
        public int NearHoleGroupMaximumCenterDistancePixels { get; set; }

        [Category("图像保存")]
        [DisplayName("是否保存")]
        [Description("是否保存检测图像。")]
        public bool SaveImageEnabled { get; set; }

        [Category("图像保存")]
        [DisplayName("抓图保存路径")]
        [Description("手动同步抓图和检测图片的根目录；每天自动创建日期子目录。")]
        [Editor(typeof(FolderPathEditor), typeof(UITypeEditor))]
        public string SaveImagePath { get; set; }

        [Category("图像保存")]
        [DisplayName("录像保存路径")]
        [Description("手动录像保存到日期目录；工件周期录像结算后保存到日期下的OK、NG或INVALID目录。")]
        [Editor(typeof(FolderPathEditor), typeof(UITypeEditor))]
        public string SaveVideoPath { get; set; }

        [Category("图像保存")]
        [DisplayName("录像时保存AIDT回放数据")]
        [Description("工件周期录像始终保存配套JSONL。此开关仅控制周期外手动录像，默认关闭；开启后随下一次手动录像保存AIDT原始结果，写入异常不阻塞检测。")]
        [DefaultValue(false)]
        public bool SaveAidtReplayDataEnabled { get; set; }

        [Category("图像保存")]
        [DisplayName("保存时效(天)")]
        [Description("检测图像保留天数。")]
        public int SaveImageRetentionDays { get; set; }

        public ProductionConfig Clone()
        {
            return new ProductionConfig
            {
                SaveImageEnabled = SaveImageEnabled,
                SaveImagePath = SaveImagePath,
                SaveVideoPath = SaveVideoPath,
                SaveAidtReplayDataEnabled = SaveAidtReplayDataEnabled,
                SaveImageRetentionDays = SaveImageRetentionDays,
                AidtRuntimePackageDirectory = AidtRuntimePackageDirectory,
                DetectionSampleIntervalMilliseconds = DetectionSampleIntervalMilliseconds,
                AutomaticWorkpieceCaptureEnabled = AutomaticWorkpieceCaptureEnabled,
                AutomaticPresenceCheckIntervalSeconds = AutomaticPresenceCheckIntervalSeconds,
                FixedCoordinateStartMinimumCornerCount = FixedCoordinateStartMinimumCornerCount,
                DynamicPositioningMinimumCornerCount = DynamicPositioningMinimumCornerCount,
                AutomaticDepartureConfirmationSeconds = AutomaticDepartureConfirmationSeconds,
                MaximumAutomaticRecordingMinutes = MaximumAutomaticRecordingMinutes,
                HoleRoiRadiusPixels = HoleRoiRadiusPixels,
                GlobalHoleMinimumStayMilliseconds = GlobalHoleMinimumStayMilliseconds,
                DualCameraHoleMinimumStayMilliseconds = DualCameraHoleMinimumStayMilliseconds,
                WorkpieceBoundaryTolerancePixels = WorkpieceBoundaryTolerancePixels,
                CornerMinimumConfidence = CornerMinimumConfidence,
                GunDetectionMinimumConfidence = GunDetectionMinimumConfidence,
                GunKeypointMinimumConfidence = GunKeypointMinimumConfidence,
                RequireSopSequenceCheck = RequireSopSequenceCheck,
                ForceResultValidationEnabled = ForceResultValidationEnabled,
                ImmediateMissingHoleNgEnabled = ImmediateMissingHoleNgEnabled,
                NearHoleGroupModeEnabled = NearHoleGroupModeEnabled,
                NearHoleGroupMaximumCenterDistancePixels = NearHoleGroupMaximumCenterDistancePixels
            };
        }
    }

    /// <summary>
    /// Hik 相机参数。
    /// </summary>
    public class HikCameraParameterInfo
    {
        public HikCameraParameterInfo()
        {
            CameraName = "当前未连接";
            DeviceAddress = "192.168.1.64";
            DevicePort = 8000;
            UserName = "admin";
            Password = string.Empty;
            Channel = 1;
            StreamType = HikStreamType.MainStream;
            TriggerMode = HikTriggerMode.Continuous;
        }

        [Category("网络连接"), DisplayName("设备地址"), Description("海康网络摄像机的 IPv4 地址或域名。")]
        public string DeviceAddress { get; set; }

        [Category("网络连接"), DisplayName("SDK 端口"), Description("设备 SDK 服务端口，海康设备通常为 8000。")]
        public ushort DevicePort { get; set; }

        [Category("网络连接"), DisplayName("用户名")]
        public string UserName { get; set; }

        [Category("网络连接"), DisplayName("密码"), PasswordPropertyText(true)]
        public string Password { get; set; }

        [Category("预览参数"), DisplayName("通道号"), Description("摄像机直连通常使用通道 1。")]
        public int Channel { get; set; }

        [Category("预览参数"), DisplayName("码流类型"), Description("实时预览、抽帧、抓拍和录像共用此码流；主码流可获得设备配置的最高图像分辨率。")]
        public HikStreamType StreamType { get; set; }

        /// <summary>
        /// 当前相机名称。
        /// </summary>
        [Browsable(false)]
        public string CameraName { get; set; }

        /// <summary>
        /// 曝光时间，单位微秒。
        /// </summary>
        [Browsable(false)]
        public double ExposureTime { get; set; }

        /// <summary>
        /// 增益。
        /// </summary>
        [Browsable(false)]
        public double Gain { get; set; }

        /// <summary>
        /// 当前触发模式。
        /// </summary>
        [Browsable(false)]
        public HikTriggerMode TriggerMode { get; set; }

        public HikCameraParameterInfo Clone()
        {
            return new HikCameraParameterInfo
            {
                CameraName = CameraName,
                DeviceAddress = DeviceAddress,
                DevicePort = DevicePort,
                UserName = UserName,
                Password = Password,
                Channel = Channel,
                StreamType = StreamType,
                ExposureTime = ExposureTime,
                Gain = Gain,
                TriggerMode = TriggerMode
            };
        }

        /// <summary>
        /// 在属性窗口的折叠行中显示连接摘要，避免暴露参数类型全名。
        /// </summary>
        public override string ToString()
        {
            return string.Format("{0}:{1}", DeviceAddress, DevicePort);
        }
    }

    /// <summary>
    /// Hik 相机触发模式。
    /// </summary>
    public enum HikTriggerMode
    {
        /// <summary>
        /// 连续采集模式。
        /// </summary>
        Continuous = 0,

        /// <summary>
        /// 触发采集模式。
        /// </summary>
        Trigger = 1
    }

    /// <summary>
    /// 海康实时预览码流类型。
    /// </summary>
    public enum HikStreamType
    {
        [Description("主码流")]
        MainStream = 0,

        [Description("子码流")]
        SubStream = 1,

        [Description("码流 3")]
        ThirdStream = 2,

        [Description("码流 4")]
        FourthStream = 3
    }

    /// <summary>
    /// SOP 动作配置。
    /// </summary>
    public class SopActionItem
    {
        public SopActionItem()
        {
            Roi = new HoleRoiDefinition();
            CameraObservations = new List<CameraObservationDefinition>();
        }

        /// <summary>
        /// 步骤序号。
        /// </summary>
        public int StepNo { get; set; }

        /// <summary>
        /// 孔位所属并行通路；旧项目默认归入通路1。
        /// </summary>
        public int LaneId { get; set; } = 1;

        /// <summary>
        /// 孔位在所属通路内的执行顺序。
        /// </summary>
        public int LaneOrder { get; set; }

        /// <summary>工位A的物理枪号；0表示尚未分配，不能用于正式拉铆判定。</summary>
        public int GunNumberA { get; set; }

        /// <summary>工位B的物理枪号，与工位A独立分配；0表示尚未分配。</summary>
        public int GunNumberB { get; set; }

        /// <summary>读取指定工位的物理枪号，未知工位返回未绑定，避免误用另一工位的枪。</summary>
        public int GetGunNumber(string workpieceSlotId)
        {
            if (string.Equals(workpieceSlotId, "A", StringComparison.OrdinalIgnoreCase))
            {
                return GunNumberA;
            }
            return string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? GunNumberB : 0;
        }

        /// <summary>
        /// 动作名称。
        /// </summary>
        public string ActionName { get; set; }

        /// <summary>
        /// 动作类型。
        /// </summary>
        public string ActionType { get; set; }

        /// <summary>
        /// 执行设备。
        /// </summary>
        public string Device { get; set; }

        /// <summary>
        /// 触发条件。
        /// </summary>
        public string TriggerCondition { get; set; }

        /// <summary>
        /// 超时时间，单位秒。
        /// </summary>
        public int TimeoutSeconds { get; set; }

        /// <summary>
        /// 是否启用该动作。
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// 动作说明。
        /// </summary>
        public string Description { get; set; }

        /// <summary>与当前SOP步骤绑定的孔位ROI。</summary>
        public HoleRoiDefinition Roi { get; set; }

        /// <summary>
        /// 保存同一步骤在不同相机图像中的独立ROI；旧版Roi字段继续作为CAM1兼容入口。
        /// </summary>
        public List<CameraObservationDefinition> CameraObservations { get; set; }

        [Browsable(false)]
        public string HoleId
        {
            get
            {
                if (Roi != null && !string.IsNullOrWhiteSpace(Roi.HoleId))
                {
                    return Roi.HoleId;
                }

                var observation = CameraObservations == null
                    ? null
                    : CameraObservations.Find(item => item != null
                        && item.Roi != null
                        && !string.IsNullOrWhiteSpace(item.Roi.HoleId));
                return observation == null ? string.Empty : observation.Roi.HoleId;
            }
        }

        public string RoiStatus
        {
            get { return Roi != null && Roi.IsConfigured ? "已确认" : "未设置"; }
        }

        public int StayTimeMs
        {
            get { return Roi == null ? 0 : Roi.MinStayMs; }
        }

        public string RoiRectangleText
        {
            get
            {
                return Roi == null || !Roi.IsConfigured
                    ? "-"
                    : string.Format("X:{0} Y:{1} W:{2} H:{3}", Roi.X, Roi.Y, Roi.Width, Roi.Height);
            }
        }

        public string AngleRangeText
        {
            get { return Roi == null ? "-" : string.Format("{0:0.#}°~{1:0.#}°", Roi.AngleMin, Roi.AngleMax); }
        }

        public SopActionItem Clone()
        {
            return new SopActionItem
            {
                StepNo = StepNo,
                LaneId = LaneId,
                LaneOrder = LaneOrder,
                GunNumberA = GunNumberA,
                GunNumberB = GunNumberB,
                ActionName = ActionName,
                ActionType = ActionType,
                Device = Device,
                TriggerCondition = TriggerCondition,
                TimeoutSeconds = TimeoutSeconds,
                Enabled = Enabled,
                Description = Description,
                Roi = Roi == null ? new HoleRoiDefinition() : Roi.Clone(),
                CameraObservations = CameraObservations == null
                    ? new List<CameraObservationDefinition>()
                    : CameraObservations.ConvertAll(item => item == null ? new CameraObservationDefinition() : item.Clone())
            };
        }

        /// <summary>
        /// 返回指定相机的观察定义，并在需要时从旧版CAM1 ROI创建兼容配置。
        /// </summary>
        public CameraObservationDefinition GetCameraObservation(string cameraId, bool createIfMissing)
        {
            CameraObservations = CameraObservations ?? new List<CameraObservationDefinition>();
            var normalizedId = string.IsNullOrWhiteSpace(cameraId) ? "CAM1" : cameraId.Trim();
            var observation = CameraObservations.Find(item => item != null
                && string.Equals(item.CameraId, normalizedId, StringComparison.OrdinalIgnoreCase));
            if (observation != null || !createIfMissing)
            {
                return observation;
            }

            observation = new CameraObservationDefinition
            {
                CameraId = normalizedId,
                Enabled = true,
                Roi = string.Equals(normalizedId, "CAM1", StringComparison.OrdinalIgnoreCase) && Roi != null
                    ? Roi.Clone()
                    : new HoleRoiDefinition
                    {
                        HoleId = Roi == null ? string.Empty : Roi.HoleId,
                        HoleName = Roi == null ? ActionName : Roi.HoleName
                    }
            };
            CameraObservations.Add(observation);
            return observation;
        }
    }

    /// <summary>
    /// 定义一个SOP步骤在指定相机视角中的ROI和启用状态。
    /// </summary>
    public class CameraObservationDefinition
    {
        /// <summary>
        /// 创建默认属于CAM1的空相机观察定义。
        /// </summary>
        public CameraObservationDefinition()
        {
            CameraId = "CAM1";
            Roi = new HoleRoiDefinition();
        }

        public string CameraId { get; set; }

        public bool Enabled { get; set; } = true;

        public HoleRoiDefinition Roi { get; set; }

        /// <summary>
        /// 创建相机观察定义的深拷贝。
        /// </summary>
        public CameraObservationDefinition Clone()
        {
            return new CameraObservationDefinition
            {
                CameraId = CameraId,
                Enabled = Enabled,
                Roi = Roi == null ? new HoleRoiDefinition() : Roi.Clone()
            };
        }

        /// <summary>
        /// 在属性窗口中显示相机编号和ROI配置状态。
        /// </summary>
        public override string ToString()
        {
            return string.Format("{0} / {1}", CameraId, Roi != null && Roi.IsConfigured ? "已配置" : "未配置");
        }
    }

    /// <summary>
    /// 孔位ROI和视觉有效动作判定参数。ROI坐标均为原始图像像素坐标。
    /// </summary>
    public class HoleRoiDefinition
    {
        public string HoleId { get; set; }
        public string HoleName { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public double AngleMin { get; set; } = 60D;
        public double AngleMax { get; set; } = 120D;
        public int MinStayMs { get; set; } = 800;
        public string ReferenceImagePath { get; set; }

        [Browsable(false)]
        public bool IsConfigured
        {
            get { return Width > 0 && Height > 0; }
        }

        public HoleRoiDefinition Clone()
        {
            return new HoleRoiDefinition
            {
                HoleId = HoleId,
                HoleName = HoleName,
                X = X,
                Y = Y,
                Width = Width,
                Height = Height,
                AngleMin = AngleMin,
                AngleMax = AngleMax,
                MinStayMs = MinStayMs,
                ReferenceImagePath = ReferenceImagePath
            };
        }
    }

    /// <summary>
    /// 项目目录清单。
    /// </summary>
    public class ProjectCatalog
    {
        public ProjectCatalog()
        {
            Projects = new List<ProjectProfile>();
        }

        /// <summary>
        /// 当前选中的项目名称。
        /// </summary>
        public string CurrentProjectName { get; set; }

        /// <summary>
        /// 项目列表。
        /// </summary>
        public List<ProjectProfile> Projects { get; set; }
    }

    /// <summary>
    /// 项目基础信息。
    /// </summary>
    public class ProjectProfile
    {
        /// <summary>
        /// 项目名称。
        /// </summary>
        public string ProjectName { get; set; }

        /// <summary>
        /// 项目说明。
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// 项目创建时间。
        /// </summary>
        public DateTime CreatedTime { get; set; }

        /// <summary>
        /// 项目对应的目录名称。
        /// </summary>
        public string FolderName { get; set; }

        public ProjectProfile Clone()
        {
            return new ProjectProfile
            {
                ProjectName = ProjectName,
                Description = Description,
                CreatedTime = CreatedTime,
                FolderName = FolderName
            };
        }
    }
}
