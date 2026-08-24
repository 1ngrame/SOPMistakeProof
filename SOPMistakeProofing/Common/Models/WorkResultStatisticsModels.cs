using System;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>
    /// 定义一次完整工件作业的最终统计分类。
    /// </summary>
    public enum WorkResultCategory
    {
        Correct = 1,
        Incorrect = 2,
        DetectionException = 3
    }

    /// <summary>
    /// 保存一次完整工件作业的统计记录，供内存或数据库仓储持久化。
    /// </summary>
    public sealed class WorkResultRecord
    {
        public string ProjectName { get; set; } = string.Empty;

        public string WorkpieceSlotId { get; set; } = string.Empty;

        public DateTime StartTimeUtc { get; set; }

        public DateTime EndTimeUtc { get; set; }

        public WorkResultCategory Category { get; set; }

        public string Reason { get; set; } = string.Empty;
    }

    /// <summary>
    /// 定义按项目和时间区间查询作业统计的条件；结束时间采用左闭右开区间。
    /// </summary>
    public sealed class WorkResultStatisticsQuery
    {
        public string ProjectName { get; set; } = string.Empty;

        public DateTime? StartTimeUtc { get; set; }

        public DateTime? EndTimeUtc { get; set; }
    }

    /// <summary>
    /// 返回指定查询区间内三类作业数量及合计。
    /// </summary>
    public sealed class WorkResultStatisticsSnapshot
    {
        public int CorrectCount { get; set; }

        public int IncorrectCount { get; set; }

        public int DetectionExceptionCount { get; set; }

        public int TotalCount
        {
            get { return CorrectCount + IncorrectCount + DetectionExceptionCount; }
        }
    }
}
