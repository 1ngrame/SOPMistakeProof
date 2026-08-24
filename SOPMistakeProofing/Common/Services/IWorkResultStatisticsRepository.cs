using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Common.Services
{
    /// <summary>
    /// 抽象作业统计的写入与区间查询，后续可直接替换为数据库实现。
    /// </summary>
    public interface IWorkResultStatisticsRepository
    {
        /// <summary>
        /// 写入一条已经完成结算的工件作业记录。
        /// </summary>
        void Add(WorkResultRecord record);

        /// <summary>
        /// 按项目和UTC时间区间返回统计快照。
        /// </summary>
        WorkResultStatisticsSnapshot Query(WorkResultStatisticsQuery query);
    }

    /// <summary>
    /// 使用进程内存保存本次运行的作业记录，程序退出后自动清空。
    /// </summary>
    public sealed class InMemoryWorkResultStatisticsRepository : IWorkResultStatisticsRepository
    {
        private readonly object _syncRoot = new object();
        private readonly List<WorkResultRecord> _records = new List<WorkResultRecord>();

        /// <summary>
        /// 将有效作业记录复制后写入内存，避免调用方后续修改原对象。
        /// </summary>
        public void Add(WorkResultRecord record)
        {
            if (record == null)
            {
                throw new ArgumentNullException(nameof(record));
            }

            lock (_syncRoot)
            {
                _records.Add(new WorkResultRecord
                {
                    ProjectName = record.ProjectName ?? string.Empty,
                    WorkpieceSlotId = record.WorkpieceSlotId ?? string.Empty,
                    StartTimeUtc = NormalizeUtc(record.StartTimeUtc),
                    EndTimeUtc = NormalizeUtc(record.EndTimeUtc),
                    Category = record.Category,
                    Reason = record.Reason ?? string.Empty
                });
            }
        }

        /// <summary>
        /// 对内存记录执行项目和左闭右开UTC时间区间筛选并汇总三类结果。
        /// </summary>
        public WorkResultStatisticsSnapshot Query(WorkResultStatisticsQuery query)
        {
            var safeQuery = query ?? new WorkResultStatisticsQuery();
            var startTimeUtc = safeQuery.StartTimeUtc.HasValue
                ? NormalizeUtc(safeQuery.StartTimeUtc.Value)
                : (DateTime?)null;
            var endTimeUtc = safeQuery.EndTimeUtc.HasValue
                ? NormalizeUtc(safeQuery.EndTimeUtc.Value)
                : (DateTime?)null;
            if (startTimeUtc.HasValue && endTimeUtc.HasValue && endTimeUtc.Value <= startTimeUtc.Value)
            {
                throw new ArgumentException("统计结束时间必须晚于开始时间。", nameof(query));
            }

            lock (_syncRoot)
            {
                var records = _records.Where(record =>
                    (string.IsNullOrWhiteSpace(safeQuery.ProjectName)
                        || string.Equals(record.ProjectName, safeQuery.ProjectName, StringComparison.OrdinalIgnoreCase))
                    && (!startTimeUtc.HasValue || record.EndTimeUtc >= startTimeUtc.Value)
                    && (!endTimeUtc.HasValue || record.EndTimeUtc < endTimeUtc.Value));
                return new WorkResultStatisticsSnapshot
                {
                    CorrectCount = records.Count(record => record.Category == WorkResultCategory.Correct),
                    IncorrectCount = records.Count(record => record.Category == WorkResultCategory.Incorrect),
                    DetectionExceptionCount = records.Count(record => record.Category == WorkResultCategory.DetectionException)
                };
            }
        }

        /// <summary>
        /// 将本地、UTC或未指定Kind的时间统一转换为UTC时间。
        /// </summary>
        private static DateTime NormalizeUtc(DateTime value)
        {
            if (value == default(DateTime))
            {
                return DateTime.UtcNow;
            }
            return value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        }
    }
}
