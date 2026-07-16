namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 软件运行时上下文中心。
    /// 统一承载当前项目、当前参数以及运行过程中的实时状态。
    /// </summary>
    public class AppRuntimeContext
    {
        /// <summary>
        /// 初始化运行时上下文默认值。
        /// </summary>
        public AppRuntimeContext()
        {
            CurrentProjectProfile = new ProjectProfile();
            CurrentProjectParameters = new ProjectParameters();
            CurrentDetectionState = new DetectionRuntimeState();
            CurrentCameraState = new CameraRuntimeState();
            CurrentStatisticsState = new StatisticsRuntimeState();
        }

        /// <summary>
        /// 当前项目名称。
        /// </summary>
        public string CurrentProjectName { get; set; }

        /// <summary>
        /// 当前项目基础信息。
        /// </summary>
        public ProjectProfile CurrentProjectProfile { get; set; }

        /// <summary>
        /// 当前项目参数快照。
        /// </summary>
        public ProjectParameters CurrentProjectParameters { get; set; }

        /// <summary>
        /// 当前检测运行状态。
        /// </summary>
        public DetectionRuntimeState CurrentDetectionState { get; set; }

        /// <summary>
        /// 当前相机运行状态。
        /// </summary>
        public CameraRuntimeState CurrentCameraState { get; set; }

        /// <summary>
        /// 当前统计运行状态。
        /// </summary>
        public StatisticsRuntimeState CurrentStatisticsState { get; set; }

        /// <summary>
        /// 生成当前运行时上下文副本。
        /// </summary>
        /// <returns>新的运行时上下文副本。</returns>
        public AppRuntimeContext Clone()
        {
            return new AppRuntimeContext
            {
                CurrentProjectName = CurrentProjectName,
                CurrentProjectProfile = CurrentProjectProfile == null ? new ProjectProfile() : CurrentProjectProfile.Clone(),
                CurrentProjectParameters = CurrentProjectParameters == null ? new ProjectParameters() : CurrentProjectParameters.Clone(),
                CurrentDetectionState = CurrentDetectionState == null ? new DetectionRuntimeState() : CurrentDetectionState.Clone(),
                CurrentCameraState = CurrentCameraState == null ? new CameraRuntimeState() : CurrentCameraState.Clone(),
                CurrentStatisticsState = CurrentStatisticsState == null ? new StatisticsRuntimeState() : CurrentStatisticsState.Clone()
            };
        }
    }
}
