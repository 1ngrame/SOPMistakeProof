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
        /// 当前项目的 SOP 动作集合。
        /// </summary>
        public List<SopActionItem> SopActions { get; set; }

        public ProjectParameters Clone()
        {
            return new ProjectParameters
            {
                ProductionConfig = ProductionConfig == null ? new ProductionConfig() : ProductionConfig.Clone(),
                CameraConfig = CameraConfig == null ? new HikCameraParameterInfo() : CameraConfig.Clone(),
                SopActions = SopActions == null ? new List<SopActionItem>() : SopActions.ConvertAll(item => item.Clone())
            };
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
            TriggerMode = HikTriggerMode.Continuous;
        }

        /// <summary>
        /// 当前相机名称。
        /// </summary>
        public string CameraName { get; set; }

        /// <summary>
        /// 曝光时间，单位微秒。
        /// </summary>
        public double ExposureTime { get; set; }

        /// <summary>
        /// 增益。
        /// </summary>
        public double Gain { get; set; }

        /// <summary>
        /// 当前触发模式。
        /// </summary>
        public HikTriggerMode TriggerMode { get; set; }

        public HikCameraParameterInfo Clone()
        {
            return new HikCameraParameterInfo
            {
                CameraName = CameraName,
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
    /// SOP 动作配置。
    /// </summary>
    public class SopActionItem
    {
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
                Description = Description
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
