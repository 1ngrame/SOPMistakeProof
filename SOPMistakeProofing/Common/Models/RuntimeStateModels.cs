namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 检测运行时状态。
    /// 用于描述当前是否运行、是否启用识别以及当前执行到的 SOP 行为。
    /// </summary>
    public class DetectionRuntimeState
    {
        /// <summary>
        /// 初始化检测运行时默认状态。
        /// </summary>
        public DetectionRuntimeState()
        {
            CurrentActionName = "未配置SOP";
            IsInspectionEnabled = true;
        }

        /// <summary>
        /// 当前是否处于运行状态。
        /// </summary>
        public bool IsRunning { get; set; }

        /// <summary>
        /// 当前是否启用识别。
        /// </summary>
        public bool IsInspectionEnabled { get; set; }

        /// <summary>
        /// 当前执行中的行为名称。
        /// </summary>
        public string CurrentActionName { get; set; }

        /// <summary>
        /// 生成当前检测运行状态副本。
        /// </summary>
        /// <returns>新的检测运行状态副本。</returns>
        public DetectionRuntimeState Clone()
        {
            return new DetectionRuntimeState
            {
                IsRunning = IsRunning,
                IsInspectionEnabled = IsInspectionEnabled,
                CurrentActionName = CurrentActionName
            };
        }
    }

    /// <summary>
    /// 相机运行时状态。
    /// 用于描述当前连接状态及生效中的关键采集参数。
    /// </summary>
    public class CameraRuntimeState
    {
        /// <summary>
        /// 初始化相机运行时默认状态。
        /// </summary>
        public CameraRuntimeState()
        {
            CameraName = "当前未连接";
            TriggerMode = HikTriggerMode.Continuous;
        }

        /// <summary>
        /// 当前相机是否已连接。
        /// </summary>
        public bool IsConnected { get; set; }

        /// <summary>
        /// 当前相机名称。
        /// </summary>
        public string CameraName { get; set; }

        /// <summary>
        /// 当前曝光时间。
        /// </summary>
        public double ExposureTime { get; set; }

        /// <summary>
        /// 当前增益值。
        /// </summary>
        public double Gain { get; set; }

        /// <summary>
        /// 当前触发模式。
        /// </summary>
        public HikTriggerMode TriggerMode { get; set; }

        /// <summary>
        /// 生成当前相机运行状态副本。
        /// </summary>
        /// <returns>新的相机运行状态副本。</returns>
        public CameraRuntimeState Clone()
        {
            return new CameraRuntimeState
            {
                IsConnected = IsConnected,
                CameraName = CameraName,
                ExposureTime = ExposureTime,
                Gain = Gain,
                TriggerMode = TriggerMode
            };
        }
    }

    /// <summary>
    /// 检测统计运行时状态。
    /// 用于承载主界面实时统计数量。
    /// </summary>
    public class StatisticsRuntimeState
    {
        /// <summary>
        /// 检测总数。
        /// </summary>
        public int TotalCount
        {
            get { return OkCount + NgCount + ErrorCount; }
        }

        /// <summary>
        /// 正确作业数量。
        /// </summary>
        public int OkCount { get; set; }

        /// <summary>
        /// 错误作业数量。
        /// </summary>
        public int NgCount { get; set; }

        /// <summary>
        /// 检测异常数量。
        /// </summary>
        public int ErrorCount { get; set; }

        /// <summary>
        /// 生成当前统计状态副本。
        /// </summary>
        /// <returns>新的统计状态副本。</returns>
        public StatisticsRuntimeState Clone()
        {
            return new StatisticsRuntimeState
            {
                OkCount = OkCount,
                NgCount = NgCount,
                ErrorCount = ErrorCount
            };
        }
    }
}
