using System;
using System.Drawing;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 单帧枪嘴/枪体检测结果。
    /// 由YOLO或其他视觉模块转换后输入动作判定器。
    /// </summary>
    public class NozzleFrameObservation
    {
        public DateTime Timestamp { get; set; }

        public bool IsDetected { get; set; }

        public PointF NozzleCenter { get; set; }

        /// <summary>
        /// 枪体图像平面角度，单位：度。
        /// 角度定义由上游视觉模块统一，例如0~180或0~360均可，但配置需保持一致。
        /// </summary>
        public double GunAngleDegrees { get; set; }

        public double Confidence { get; set; }

        /// <summary>
        /// 当前帧是否检测到拉铆枪启动信号的上升沿或启动事件。
        /// </summary>
        public bool GunStartSignal { get; set; }

        /// <summary>
        /// 当前帧是否检测到拉铆枪停止信号的上升沿或停止事件。
        /// </summary>
        public bool GunStopSignal { get; set; }

        /// <summary>
        /// 当前帧是否包含可用的拉铆枪启停信号。
        /// </summary>
        public bool IsGunSignalAvailable { get; set; }

        public NozzleFrameObservation()
        {
            Timestamp = DateTime.Now;
        }
    }
}
