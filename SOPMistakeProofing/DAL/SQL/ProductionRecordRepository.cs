using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.DAL
{
    /// <summary>PLC 正常结束的工件记录；起止时间使用接受到信号时冻结的 UTC 时间。</summary>
    public sealed class ProductionRecord
    {
        public string SessionId { get; set; }
        public string SlotId { get; set; }
        public string ProjectName { get; set; }
        public string WorkpieceNumber { get; set; }
        public DateTime StartTimestampUtc { get; set; }
        public DateTime EndTimestampUtc { get; set; }
        public string Status { get; set; }
        public string Reason { get; set; }
        public double DurationSeconds => (EndTimestampUtc - StartTimestampUtc).TotalSeconds;
        public string StartTimeText => StartTimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff");
        public string EndTimeText => EndTimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff");
    }

    /// <summary>独立迁移生产记录表；SessionId 唯一约束防止重复结束信号增加产量。</summary>
    public sealed class ProductionRecordRepository
    {
        private readonly string _connectionString;

        /// <summary>默认沿用现有测量数据库；测试可传入独立数据库连接字符串。</summary>
        public ProductionRecordRepository(string connectionString = null)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                SQLiteHelper.Init();
                connectionString = SQLiteHelper.ConStr;
            }
            _connectionString = connectionString;
        }

        /// <summary>保存首次正常结束结果；重复会话返回 false，输入或数据库错误直接抛出供调用方报告。</summary>
        public bool Save(ProductionRecord record)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));
            if (string.IsNullOrWhiteSpace(record.SessionId)) throw new ArgumentException("生产记录缺少周期会话号。");
            if (record.SlotId != "A" && record.SlotId != "B") throw new ArgumentException("生产记录工位必须为 A 或 B。");
            if (record.Status != "OK" && record.Status != "NG" && record.Status != "Invalid")
                throw new ArgumentException("生产结果必须为 OK、NG 或 Invalid。");
            ValidateUtc(record.StartTimestampUtc, nameof(record.StartTimestampUtc));
            ValidateUtc(record.EndTimestampUtc, nameof(record.EndTimestampUtc));
            if (record.EndTimestampUtc < record.StartTimestampUtc) throw new ArgumentException("工件结束时间早于开始时间。");

            using (var connection = OpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"INSERT INTO ProductionWorkpiece
                    (SessionId, SlotId, ProjectName, WorkpieceNumber, StartUtcTicks, EndUtcTicks,
                     DurationSeconds, Status, Reason, ShiftName, ShiftDate)
                    VALUES ($session, $slot, $project, $number, $start, $end,
                            $duration, $status, $reason, $shift, $date)
                    ON CONFLICT(SessionId) DO NOTHING;";
                command.Parameters.AddWithValue("$session", record.SessionId);
                command.Parameters.AddWithValue("$slot", record.SlotId);
                command.Parameters.AddWithValue("$project", record.ProjectName ?? "");
                command.Parameters.AddWithValue("$number", record.WorkpieceNumber ?? "");
                command.Parameters.AddWithValue("$start", record.StartTimestampUtc.Ticks);
                command.Parameters.AddWithValue("$end", record.EndTimestampUtc.Ticks);
                command.Parameters.AddWithValue("$duration", record.DurationSeconds);
                command.Parameters.AddWithValue("$status", record.Status);
                command.Parameters.AddWithValue("$reason", record.Reason ?? "");
                // 兼容已部署数据库的NOT NULL旧列；新记录不再计算或使用班次。
                command.Parameters.AddWithValue("$shift", string.Empty);
                command.Parameters.AddWithValue("$date", string.Empty);
                return command.ExecuteNonQuery() == 1;
            }
        }

        /// <summary>按结束时间查询左闭右开 UTC 区间，可筛选工位；无记录返回空列表。</summary>
        public List<ProductionRecord> Query(DateTime startUtc, DateTime endUtc, string slotId = null)
        {
            ValidateUtc(startUtc, nameof(startUtc));
            ValidateUtc(endUtc, nameof(endUtc));
            if (endUtc <= startUtc) throw new ArgumentException("结束时间必须晚于开始时间。");
            var records = new List<ProductionRecord>();
            using (var connection = OpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"SELECT SessionId, SlotId, ProjectName, WorkpieceNumber,
                    StartUtcTicks, EndUtcTicks, Status, Reason
                    FROM ProductionWorkpiece WHERE EndUtcTicks >= $start AND EndUtcTicks < $end"
                    + (string.IsNullOrEmpty(slotId) ? "" : " AND SlotId = $slot")
                    + " ORDER BY EndUtcTicks, SlotId, SessionId;";
                command.Parameters.AddWithValue("$start", startUtc.Ticks);
                command.Parameters.AddWithValue("$end", endUtc.Ticks);
                if (!string.IsNullOrEmpty(slotId)) command.Parameters.AddWithValue("$slot", slotId);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        records.Add(new ProductionRecord
                        {
                            SessionId = reader.GetString(0), SlotId = reader.GetString(1),
                            ProjectName = reader.GetString(2), WorkpieceNumber = reader.GetString(3),
                            StartTimestampUtc = new DateTime(reader.GetInt64(4), DateTimeKind.Utc),
                            EndTimestampUtc = new DateTime(reader.GetInt64(5), DateTimeKind.Utc),
                            Status = reader.GetString(6), Reason = reader.GetString(7)
                        });
                    }
                }
            }
            return records;
        }

        /// <summary>在SQLite中汇总指定结束时间区间及项目的已落库工件，避免为主界面加载全部明细。</summary>
        public WorkResultStatisticsSnapshot QueryStatistics(DateTime startUtc, DateTime endUtc, string projectName = null)
        {
            ValidateUtc(startUtc, nameof(startUtc));
            ValidateUtc(endUtc, nameof(endUtc));
            if (endUtc <= startUtc) throw new ArgumentException("结束时间必须晚于开始时间。");
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = @"SELECT
                COALESCE(SUM(CASE WHEN Status='OK' THEN 1 ELSE 0 END),0),
                COALESCE(SUM(CASE WHEN Status='NG' THEN 1 ELSE 0 END),0),
                COALESCE(SUM(CASE WHEN Status='Invalid' THEN 1 ELSE 0 END),0)
                FROM ProductionWorkpiece WHERE EndUtcTicks >= $start AND EndUtcTicks < $end"
                + (projectName == null ? "" : " AND ProjectName = $project COLLATE NOCASE");
            command.Parameters.AddWithValue("$start", startUtc.Ticks);
            command.Parameters.AddWithValue("$end", endUtc.Ticks);
            if (projectName != null) command.Parameters.AddWithValue("$project", projectName);
            using var reader = command.ExecuteReader();
            reader.Read();
            return new WorkResultStatisticsSnapshot
            {
                CorrectCount = reader.GetInt32(0), IncorrectCount = reader.GetInt32(1),
                DetectionExceptionCount = reader.GetInt32(2)
            };
        }

        /// <summary>每次打开均兼容已有数据库建表，不依赖 SQLiteHelper 仅首次建库的迁移逻辑。</summary>
        private SqliteConnection OpenConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            try
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"CREATE TABLE IF NOT EXISTS ProductionWorkpiece (
                        SessionId TEXT PRIMARY KEY NOT NULL, SlotId TEXT NOT NULL,
                        ProjectName TEXT NOT NULL, WorkpieceNumber TEXT NOT NULL,
                        StartUtcTicks INTEGER NOT NULL, EndUtcTicks INTEGER NOT NULL,
                        DurationSeconds REAL NOT NULL CHECK(DurationSeconds >= 0),
                        Status TEXT NOT NULL CHECK(Status IN ('OK','NG','Invalid')),
                        Reason TEXT NOT NULL, ShiftName TEXT NOT NULL, ShiftDate TEXT NOT NULL);
                        CREATE INDEX IF NOT EXISTS IX_ProductionWorkpiece_EndUtcTicks
                        ON ProductionWorkpiece(EndUtcTicks);
                        CREATE INDEX IF NOT EXISTS IX_ProductionWorkpiece_SlotEndUtcTicks
                        ON ProductionWorkpiece(SlotId, EndUtcTicks);";
                    command.ExecuteNonQuery();
                }
                return connection;
            }
            catch
            {
                connection.Dispose();
                throw;
            }
        }

        /// <summary>拒绝含糊时区的时间，避免区间查询发生隐式时间偏移。</summary>
        private static void ValidateUtc(DateTime value, string parameterName)
        {
            if (value.Kind != DateTimeKind.Utc) throw new ArgumentException("时间必须为 UTC。", parameterName);
        }
    }
}
