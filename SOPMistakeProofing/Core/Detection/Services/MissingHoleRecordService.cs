using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 将每个已完成工件周期的漏检孔位写入独立CSV文件，避免混入检测日志。
    /// </summary>
    internal static class MissingHoleRecordService
    {
        private static readonly object FileSync = new object();
        private static readonly UTF8Encoding Utf8WithBom = new UTF8Encoding(true);
        private const string CsvHeader = "项目,工件位,开始时间,结束时间,检测结果,总孔数,漏检数量,漏检孔位,录像文件名,录像完整路径";

        /// <summary>
        /// 按结束日期追加一条周期记录，并返回实际写入的漏检统计文件路径。
        /// </summary>
        internal static string AppendCycleRecord(
            string applicationDirectory,
            string projectName,
            WorkpieceCycleResult result,
            int totalHoleCount,
            IEnumerable<string> recordingPaths = null)
        {
            if (result == null || !result.Accepted)
            {
                throw new ArgumentException("只能记录已接收并完成结算的工件周期。", nameof(result));
            }

            var endTime = result.EndTimestamp.Kind == DateTimeKind.Utc
                ? result.EndTimestamp.ToLocalTime()
                : result.EndTimestamp;
            var startTime = result.StartTimestamp.Kind == DateTimeKind.Utc
                ? result.StartTimestamp.ToLocalTime()
                : result.StartTimestamp;
            var outputDirectory = Path.Combine(
                string.IsNullOrWhiteSpace(applicationDirectory) ? AppDomain.CurrentDomain.BaseDirectory : applicationDirectory,
                "MissingHoleRecords",
                endTime.ToString("yyyyMMdd"));
            var outputPath = Path.Combine(outputDirectory, "漏检孔位统计.csv");
            var missingHoleIds = string.IsNullOrWhiteSpace(result.PendingHoleId)
                ? Array.Empty<string>()
                : result.PendingHoleId.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

            var videos = (recordingPaths ?? Array.Empty<string>())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            lock (FileSync)
            {
                Directory.CreateDirectory(outputDirectory);
                // 当日旧表保持原样，新格式另表追加，避免旧表头与新数据列数不一致。
                if (File.Exists(outputPath) && new FileInfo(outputPath).Length > 0)
                {
                    using var reader = new StreamReader(outputPath, Encoding.UTF8);
                    if (!string.Equals(reader.ReadLine(), CsvHeader, StringComparison.Ordinal))
                        outputPath = Path.Combine(outputDirectory, "漏检孔位统计_含录像.csv");
                }
                var writeHeader = !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0;
                using var writer = new StreamWriter(outputPath, true, Utf8WithBom);
                if (writeHeader)
                {
                    writer.WriteLine(CsvHeader);
                }
                writer.WriteLine(string.Join(",", new[]
                {
                    EscapeCsv(projectName),
                    EscapeCsv(result.WorkpieceSlotId),
                    EscapeCsv(startTime.ToString("yyyy-MM-dd HH:mm:ss.fff")),
                    EscapeCsv(endTime.ToString("yyyy-MM-dd HH:mm:ss.fff")),
                    EscapeCsv((result.IsVisualOnly ? "VISUAL_" : string.Empty) + result.Status.ToString().ToUpperInvariant()),
                    Math.Max(0, totalHoleCount).ToString(),
                    missingHoleIds.Length.ToString(),
                    EscapeCsv(string.Join("|", missingHoleIds)),
                    EscapeCsv(videos.Length == 0 ? "无录像记录" : string.Join("|", videos.Select(Path.GetFileName))),
                    EscapeCsv(string.Join("|", videos))
                }));
            }

            return outputPath;
        }

        /// <summary>
        /// 转义CSV字段中的引号、逗号和换行，保证项目名或孔位名不会破坏列结构。
        /// </summary>
        private static string EscapeCsv(string value)
        {
            var safeValue = value ?? string.Empty;
            return safeValue.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0
                ? safeValue
                : "\"" + safeValue.Replace("\"", "\"\"") + "\"";
        }
    }
}
