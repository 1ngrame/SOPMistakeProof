using System;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 一次拉铆动作事件。
    /// 注意：该事件表示视觉有效动作，不等价于真实拉铆完成质量确认。
    /// </summary>
    public class RivetingActionEvent
    {
        public string HoleId { get; set; }

        public int StepNo { get; set; }

        public DateTime StartTime { get; set; }

        public DateTime HoldQualifiedTime { get; set; }

        public DateTime GunStartTime { get; set; }

        public DateTime GunStopTime { get; set; }

        public DateTime EndTime { get; set; }

        public int DurationMilliseconds
        {
            get { return (int)(EndTime - StartTime).TotalMilliseconds; }
        }

        public int HoldMilliseconds { get; set; }

        /// <summary>本次有效连续停留期间枪嘴到孔位中心的最小像素距离。</summary>
        public double MinimumCenterDistancePixels { get; set; } = double.NaN;

        public int GunRunMilliseconds
        {
            get
            {
                return GunStartTime == DateTime.MinValue || GunStopTime == DateTime.MinValue
                    ? 0
                    : (int)(GunStopTime - GunStartTime).TotalMilliseconds;
            }
        }

        public bool HasGunStartStopSignal
        {
            get { return GunStartTime != DateTime.MinValue && GunStopTime != DateTime.MinValue; }
        }

        public bool IsValid { get; set; }

        public string Message { get; set; }

        public RivetingActionEvent()
        {
            HoleId = string.Empty;
            Message = string.Empty;
        }
    }
}
