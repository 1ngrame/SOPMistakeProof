using System;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>一个工件内一把枪实际采样到的状态边沿；独立于孔位绑定、质量及顺序判定。</summary>
    public sealed class PlcGunSignalStatistics
    {
        public int GunNumber { get; set; }
        public int ExpectedHoleCount { get; set; }
        public int StartCount { get; private set; }
        public int StopCount { get; private set; }
        public int ReadFailureCount { get; private set; }
        public int BaselineCount { get; private set; }
        public int SampleCount { get; private set; }
        public bool? FirstStateFinished { get; private set; }
        public bool? LastStateFinished { get; private set; }
        public DateTime? FirstSampleAtUtc { get; private set; }
        public DateTime? LastSampleAtUtc { get; private set; }

        /// <summary>首次或读失败后的首样本只建基线；连续采样中下降沿计启动、上升沿计停止，拒绝逆序样本。</summary>
        public bool Observe(bool finished, DateTime timestamp)
        {
            if (LastSampleAtUtc.HasValue && timestamp < LastSampleAtUtc.Value) return false;
            SampleCount++;
            if (!FirstSampleAtUtc.HasValue)
            {
                FirstSampleAtUtc = timestamp;
                FirstStateFinished = finished;
            }
            bool changed = LastStateFinished.HasValue && LastStateFinished.Value != finished;
            if (!LastStateFinished.HasValue) BaselineCount++;
            if (changed)
            {
                if (finished) StopCount++;
                else StartCount++;
            }
            LastStateFinished = finished;
            LastSampleAtUtc = timestamp;
            return changed;
        }

        /// <summary>记录一次状态采样失败并撤销边沿基线，避免把通信空档两端状态误算为确定的信号。</summary>
        public void RecordReadFailure()
        {
            ReadFailureCount++;
            LastStateFinished = null;
        }

        /// <summary>冻结值类型字段，后台归档不会随当前周期继续轮询而变化。</summary>
        public PlcGunSignalStatistics Snapshot()
        {
            return (PlcGunSignalStatistics)MemberwiseClone();
        }

        /// <summary>给出可核对的次数和相对配置孔数的差额；明确采样不足与实际PLC未发信号并不等价。</summary>
        public string Describe()
        {
            var detail = $"枪{GunNumber}：配置{ExpectedHoleCount}孔，启动{StartCount}次，停止{StopCount}次，"
                + $"启动差额{StartCount - ExpectedHoleCount:+0;-0;0}，停止差额{StopCount - ExpectedHoleCount:+0;-0;0}，状态读失败{ReadFailureCount}次。";
            if (SampleCount == 0) detail += " 本周期没有成功状态采样。";
            if (FirstStateFinished == false) detail += " 首次采样已为作业中，未观察到该次启动边沿。";
            if (BaselineCount > 1) detail += $" 共建立{BaselineCount}次基线，通信空档内信号数量未知。";
            if (LastStateFinished == false) detail += " 最后状态仍为作业中。";
            return detail;
        }
    }
}
