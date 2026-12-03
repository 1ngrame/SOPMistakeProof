using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>将冻结的工件诊断快照保存为可阅读、可打印的 HTML 和完整 JSON。</summary>
    public static class WorkpieceDiagnosticReportWriter
    {
        /// <summary>写出两份独立报告；每份先写临时文件再替换目标，失败由归档调用方处理。</summary>
        public static IReadOnlyList<string> Save(string directory, WorkpieceDiagnosticReport report)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("诊断报告目录不能为空。", nameof(directory));
            if (report == null) throw new ArgumentNullException(nameof(report));
            Directory.CreateDirectory(directory);
            string htmlPath = Path.Combine(directory, "孔位诊断表.html");
            string jsonPath = Path.Combine(directory, "孔位诊断表.json");
            var settings = new JsonSerializerSettings { Formatting = Formatting.Indented };
            settings.Converters.Add(new StringEnumConverter());
            string json = JsonConvert.SerializeObject(report, settings);
            WriteAtomically(htmlPath, BuildHtml(report));
            WriteAtomically(jsonPath, json);
            return new[] { htmlPath, jsonPath };
        }

        /// <summary>构建不依赖网络或脚本的报告，所有业务文字均经过 HTML 编码。</summary>
        private static string BuildHtml(WorkpieceDiagnosticReport report)
        {
            var html = new StringBuilder();
            html.Append("<!doctype html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>孔位诊断表</title><style>");
            html.Append(@"
:root{color-scheme:light}*{box-sizing:border-box}body{margin:0;background:#edf1f5;color:#1e293b;font:14px/1.6 'Microsoft YaHei','Segoe UI',sans-serif}.page{max-width:1440px;margin:24px auto;background:white;padding:28px;border:1px solid #d4dce5;border-radius:10px}h1{font-size:25px;margin:0 0 5px}.subtitle{color:#64748b;margin:0 0 20px}.meta{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px 22px;margin:0 0 18px}.meta div{min-width:0}.meta dt{color:#64748b;font-size:12px}.meta dd{margin:0;font-weight:600;overflow-wrap:anywhere;white-space:pre-wrap}.conclusion{padding:12px 16px;background:#f1f5f9;border-left:4px solid #475569;white-space:pre-wrap;overflow-wrap:anywhere}.legend{display:flex;flex-wrap:wrap;gap:8px;margin:16px 0}.badge{display:inline-block;border:1px solid;padding:3px 8px;border-radius:4px;font-size:12px;font-weight:600}.neutral{color:#475569;background:#f1f5f9;border-color:#aab5c3}.ok{color:#136c32;background:#e5f8eb;border-color:#33a859}.visual{color:#765000;background:#fff5c2;border-color:#dfba1c}.timing{color:#005e88;background:#ddf3ff;border-color:#189bcf}.force{color:#972252;background:#ffe5f0;border-color:#e765a0}.sequence{color:#ad2929;background:#ffe7e4;border-color:#eb675c}table{border-collapse:collapse;width:100%;table-layout:fixed}th,td{border:1px solid #ccd5df;padding:10px 8px;vertical-align:top;text-align:left;overflow-wrap:anywhere;word-break:break-word}th{background:#e9eef5;font-size:13px}td{white-space:pre-wrap}th.hole{width:10%}th.state{width:8%}th.reason{width:28%}th.details{width:30%}.identity{font-size:12px;color:#64748b;margin-top:4px}.unbound td:first-child{border-left:4px solid #dfba1c}.empty{text-align:center;color:#64748b;padding:28px}.footnote{color:#64748b;font-size:12px;margin-top:16px}thead{display:table-header-group}tr{break-inside:avoid;page-break-inside:avoid}@media(max-width:760px){.page{margin:0;border-radius:0;padding:12px}.meta{grid-template-columns:repeat(2,minmax(0,1fr))}th,td{padding:6px 4px;font-size:12px}.badge{padding:2px 4px;font-size:11px}}@page{size:A4 landscape;margin:12mm}@media print{body{background:white;font-size:10px}.page{max-width:none;margin:0;padding:0;border:0;border-radius:0}h1{font-size:19px}.subtitle,.legend{margin-bottom:10px}.meta{gap:5px 15px}.badge{font-size:10px;padding:1px 4px}th,td{padding:6px 5px}*{-webkit-print-color-adjust:exact;print-color-adjust:exact}.footnote{font-size:10px}}
");
            html.Append("</style></head><body><main class=\"page\"><h1>孔位诊断表</h1><p class=\"subtitle\">工件结束时的诊断快照 · 与本工件视频一起保存</p><dl class=\"meta\">");
            AppendMetadata(html, "项目", report.ProjectName);
            AppendMetadata(html, "工件通路", report.WorkpieceSlotId);
            AppendMetadata(html, "工件号", string.IsNullOrWhiteSpace(report.WorkpieceNumber) ? "未编号" : report.WorkpieceNumber);
            AppendMetadata(html, "整件结果", report.Result);
            AppendMetadata(html, "检测模式", DescribeMode(report.DetectionMode));
            AppendMetadata(html, "拉力判定", report.DetectionMode == "visual_only" ? "不适用" : report.ForceResultValidationEnabled ? "启用" : "未启用");
            AppendMetadata(html, "周期标识", report.SessionId);
            AppendMetadata(html, "开始时间（本地）", FormatLocalTime(report.StartedAtUtc));
            AppendMetadata(html, "结束时间（本地）", FormatLocalTime(report.EndedAtUtc));
            html.Append("</dl><div class=\"conclusion\"><strong>结论：</strong>").Append(Encode(report.Conclusion)).Append("</div>");
            AppendGunSignalStatistics(html, report.GunSignalStatistics);
            html.Append("<div class=\"legend\"><span class=\"badge ok\">通过</span><span class=\"badge visual\">视觉 / 绑定异常</span><span class=\"badge timing\">起止异常</span><span class=\"badge force\">拉力异常</span><span class=\"badge sequence\">顺序异常</span><span class=\"badge neutral\">未确认 / 不适用</span></div>");
            html.Append("<table><thead><tr><th class=\"hole\">孔位 / 动作</th><th class=\"state\">视觉</th><th class=\"state\">起止</th><th class=\"state\">拉力</th><th class=\"state\">顺序</th><th class=\"state\">节拍(s)</th><th class=\"reason\">原因分析</th><th class=\"details\">详细证据</th></tr></thead><tbody>");
            if (report.Entries == null || report.Entries.Count == 0)
                html.Append("<tr><td colspan=\"8\" class=\"empty\">本周期没有可显示的孔位或动作记录。</td></tr>");
            else
                foreach (var entry in report.Entries)
                    AppendEntry(html, entry);
            html.Append("</tbody></table><p class=\"footnote\">各项证据独立显示；同一行可同时存在多项异常。“未确认”不等于已确定的视觉漏检。未绑定动作不能直接归因到具体孔位。详细原始数据见同目录 JSON 文件。</p></main></body></html>");
            return html.ToString();
        }

        /// <summary>逐枪展示原始状态边沿次数及相对配置孔数的差额，强调数量核对不能替代孔位合格判断。</summary>
        private static void AppendGunSignalStatistics(StringBuilder html, IReadOnlyList<PlcGunSignalStatistics> statistics)
        {
            if (statistics == null || statistics.Count == 0) return;
            html.Append("<h2>周期枪信号统计</h2><p>True→False计启动，False→True计停止；首次读数及通信中断后的首个读数只建立基线。立即NG后继续统计至工件结束。</p>");
            html.Append("<table><thead><tr><th>枪号</th><th>配置孔数</th><th>启动次数</th><th>停止次数</th><th>启动差额</th><th>停止差额</th><th>状态读失败次数</th></tr></thead><tbody>");
            foreach (var item in statistics)
            {
                html.Append("<tr><td>").Append(item.GunNumber).Append("</td><td>").Append(item.ExpectedHoleCount)
                    .Append("</td><td>").Append(item.StartCount).Append("</td><td>").Append(item.StopCount)
                    .Append("</td><td>").Append(item.StartCount - item.ExpectedHoleCount)
                    .Append("</td><td>").Append(item.StopCount - item.ExpectedHoleCount)
                    .Append("</td><td>").Append(item.ReadFailureCount).Append("</td></tr>");
            }
            html.Append("</tbody></table><p class=\"footnote\">差额=实际次数−配置孔数，负数表示不足、正数表示超出。数量相等不代表各孔已合格；短脉冲、首次采样前及通信空档内的信号可能未被观察。正常停止、中断或故障收尾均以本报告周期为界。</p>");
            foreach (var item in statistics)
                html.Append("<p>").Append(Encode(item.Describe())).Append("</p>");
        }

        /// <summary>追加单条诊断，保持原始顺序并将长原因与详细证据完整展开。</summary>
        private static void AppendEntry(StringBuilder html, HoleDiagnosticEntry entry)
        {
            if (entry == null) return;
            html.Append(entry.IsUnbound ? "<tr class=\"unbound\"><td>" : "<tr><td>");
            html.Append(Encode(entry.IsUnbound ? "未绑定" : entry.HoleId));
            if (entry.GunNumber.HasValue || entry.ActionId.HasValue)
            {
                html.Append("<div class=\"identity\">");
                if (entry.GunNumber.HasValue) html.Append("枪 ").Append(entry.GunNumber.Value.ToString(CultureInfo.InvariantCulture));
                if (entry.ActionId.HasValue) html.Append(" · 动作 ").Append(entry.ActionId.Value.ToString(CultureInfo.InvariantCulture));
                html.Append("</div>");
            }
            html.Append("</td>");
            AppendCell(html, entry.Diagnostic?.Visual);
            AppendCell(html, entry.Diagnostic?.Timing);
            AppendCell(html, entry.Diagnostic?.Force);
            AppendCell(html, entry.Diagnostic?.Sequence);
            html.Append("<td>").Append(entry.Diagnostic?.TaktSeconds?.ToString("0.000", CultureInfo.InvariantCulture) ?? "—").Append("</td>");
            html.Append("<td>").Append(Encode(entry.Diagnostic?.Reason)).Append("</td><td>").Append(Encode(entry.Diagnostic?.Details)).Append("</td></tr>");
        }

        /// <summary>将诊断语义映射到固定样式，文字与颜色同时表达状态。</summary>
        private static void AppendCell(StringBuilder html, HoleDiagnosticCell cell)
        {
            string css = cell?.Tone switch
            {
                HoleDiagnosticTone.Ok => "ok",
                HoleDiagnosticTone.VisualWarning => "visual",
                HoleDiagnosticTone.TimingWarning => "timing",
                HoleDiagnosticTone.ForceWarning => "force",
                HoleDiagnosticTone.SequenceWarning => "sequence",
                _ => "neutral"
            };
            html.Append("<td><span class=\"badge ").Append(css).Append("\">").Append(Encode(cell?.Text)).Append("</span></td>");
        }

        /// <summary>追加一项页头信息，防止外部工件号和项目名注入 HTML。</summary>
        private static void AppendMetadata(StringBuilder html, string name, string value)
        {
            html.Append("<div><dt>").Append(Encode(name)).Append("</dt><dd>").Append(Encode(value)).Append("</dd></div>");
        }

        /// <summary>为已知模式显示明确中文说明，未知模式保留原值供追踪。</summary>
        private static string DescribeMode(string mode)
        {
            switch (mode?.Trim().ToUpperInvariant())
            {
                case "PLC":
                case "PLCJOINT":
                case "PLC_JOINT":
                    return "PLC 联合判定（视觉、拉铆起止及已启用的拉力、顺序规则）";
                case "VISUALONLY":
                case "VISUAL_ONLY":
                    return "仅视觉判定（不含 PLC 起止与拉力验证）";
                default:
                    return string.IsNullOrWhiteSpace(mode) ? "未记录" : mode;
            }
        }

        /// <summary>将 UTC 快照时间转换为本机时区，并保留毫秒与时区偏移便于对照录像。</summary>
        private static string FormatLocalTime(DateTime utc)
        {
            if (utc == default) return "未记录";
            DateTime normalized = utc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(utc, DateTimeKind.Utc) : utc;
            return normalized.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture);
        }

        /// <summary>统一编码动态文字；空值使用占位符，HTML 中保留换行。</summary>
        private static string Encode(string value)
        {
            return WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(value) ? "—" : value);
        }

        /// <summary>同目录临时写入完成后替换目标，避免读取到写了一半的报告。</summary>
        private static void WriteAtomically(string path, string content)
        {
            string temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporaryPath, content, new UTF8Encoding(false));
            File.Move(temporaryPath, path, true);
        }
    }
}
