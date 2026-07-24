namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 拉铆动作有效性判定参数。
    /// </summary>
    public class RivetingActionJudgeConfig
    {
        /// <summary>
        /// 最低检测置信度。
        /// </summary>
        public double MinConfidence { get; set; }

        /// <summary>
        /// 允许连续丢失/不满足条件的帧数。用于抵抗YOLO抖动。
        /// </summary>
        public int MaxLostFrames { get; set; }

        /// <summary>
        /// ROI内枪嘴中心点最大允许抖动半径，单位：像素。
        /// </summary>
        public double MaxPositionJitterPixels { get; set; }

        /// <summary>
        /// ROI内枪体角度最大允许抖动，单位：度。
        /// </summary>
        public double MaxAngleJitterDegrees { get; set; }

        /// <summary>
        /// 要求枪嘴方向指向孔位中心时的最大夹角，单位：度。
        /// 若上游只能提供枪体角度，可暂时放宽该值。
        /// </summary>
        public double MaxPointingErrorDegrees { get; set; }

        /// <summary>
        /// 是否要求先进入外围ROI，再进入核心ROI。
        /// </summary>
        public bool RequireOuterBeforeCore { get; set; }

        /// <summary>
        /// 是否在离开核心ROI后才生成完成事件。
        /// </summary>
        public bool CompleteOnLeaveCoreRoi { get; set; }

        /// <summary>
        /// 是否要求核心ROI内必须出现拉铆枪启动和停止信号，才判定为有效动作。
        /// </summary>
        public bool RequireGunStartStopSignal { get; set; }

        public RivetingActionJudgeConfig()
        {
            MinConfidence = 0.5;
            MaxLostFrames = 2;
            MaxPositionJitterPixels = 12;
            MaxAngleJitterDegrees = 20;
            MaxPointingErrorDegrees = 45;
            RequireOuterBeforeCore = true;
            CompleteOnLeaveCoreRoi = true;
            RequireGunStartStopSignal = false;
        }
    }
}
