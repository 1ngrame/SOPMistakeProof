using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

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
            ProductionConfig = new ProductionConfig();
            CameraConfig = new HikCameraParameterInfo();
            Camera2DeviceConfig = CameraConfig.Clone();
            Camera1Config = new CameraTuningParameters();
            Camera2Config = new CameraTuningParameters();
            SopActions = new List<SopActionItem>();
        }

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
        /// 当前项目的 SOP 动作集合。
        /// </summary>
        public List<SopActionItem> SopActions { get; set; }

        public ProjectParameters Clone()
        {
            return new ProjectParameters
            {
                ProductionConfig = ProductionConfig == null ? new ProductionConfig() : ProductionConfig.Clone(),
                CameraConfig = CameraConfig == null ? new HikCameraParameterInfo() : CameraConfig.Clone(),
                Camera2DeviceConfig = Camera2DeviceConfig == null
                    ? (CameraConfig == null ? new HikCameraParameterInfo() : CameraConfig.Clone())
                    : Camera2DeviceConfig.Clone(),
                Camera1Config = Camera1Config == null ? new CameraTuningParameters() : Camera1Config.Clone(),
                Camera2Config = Camera2Config == null ? new CameraTuningParameters() : Camera2Config.Clone(),
                SopActions = SopActions == null ? new List<SopActionItem>() : SopActions.ConvertAll(item => item.Clone())
            };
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
        public ProductionConfig()
        {
            SaveImageEnabled = true;
            SaveImageRetentionDays = 30;
            SaveImagePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images");
        }

        [Category("图像保存")]
        [DisplayName("是否保存")]
        [Description("是否保存检测图像。")]
        public bool SaveImageEnabled { get; set; }

        [Category("图像保存")]
        [DisplayName("保存路径")]
        [Description("检测图像保存目录。")]
        public string SaveImagePath { get; set; }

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
                SaveImageRetentionDays = SaveImageRetentionDays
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
            StreamType = HikStreamType.SubStream;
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

        [Category("预览参数"), DisplayName("码流类型"), Description("实时检测预览建议先使用子码流。")]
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
        }

        /// <summary>
        /// 步骤序号。
        /// </summary>
        public int StepNo { get; set; }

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

        [Browsable(false)]
        public string HoleId
        {
            get { return Roi == null ? string.Empty : Roi.HoleId; }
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
                ActionName = ActionName,
                ActionType = ActionType,
                Device = Device,
                TriggerCondition = TriggerCondition,
                TimeoutSeconds = TimeoutSeconds,
                Enabled = Enabled,
                Description = Description,
                Roi = Roi == null ? new HoleRoiDefinition() : Roi.Clone()
            };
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
