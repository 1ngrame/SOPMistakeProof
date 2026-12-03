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

        /// <summary>真实PLC事件的物理枪号；视觉调试事件保持0。</summary>
        public int GunNumber { get; set; }

        /// <summary>启动时读取的PLC计数，仅用于诊断，不作为动作关联键。</summary>
        public ushort PlcRivetIndex { get; set; }

        /// <summary>工件内由软件分配的唯一动作编号，用于关联晚到视觉和已缓存拉力结果。</summary>
        public long ActionId { get; set; }

        /// <summary>收到结束信号后读取的拉力结果，1为OK、2为NG、0为未确认。</summary>
        public ushort PlcResultCode { get; set; }

        /// <summary>本周期是否校验拉力；默认开启以保持旧项目和既有事件的判定规则。</summary>
        public bool ForceResultValidationEnabled { get; set; } = true;

        /// <summary>线上完成必须有合法枪号和真实起止时序；仅在使能时要求本次拉力OK。</summary>
        public bool HasPlcRivetingConfirmation => GunNumber >= 1 && GunNumber <= 3
            && HasGunStartStopSignal && GunStopTime >= GunStartTime
            && (!ForceResultValidationEnabled || PlcResultCode == 1);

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
