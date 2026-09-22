using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>保存单件单会话的独立日志；序号保证并发提交的显示顺序，封存后内容不再变化。</summary>
    public sealed class WorkpieceCycleLog
    {
        private readonly object _sync = new object();
        private readonly string _slotId;
        private readonly string _sessionId;
        private readonly string _workpieceNumber;
        private readonly string _projectName;
        private readonly DateTime _startedAtUtc;
        private readonly List<(long Sequence, DateTime RecordedAtUtc, string Message, bool IsTail)> _entries =
            new List<(long, DateTime, string, bool)>();
        private DateTime? _endSignalAtUtc;
        private DateTime? _sealedAtUtc;
        private string _sealReason;

        /// <summary>冻结工位、会话、原始SN及项目，建立独立工件日志；未指定时区的时间按UTC处理。</summary>
        public WorkpieceCycleLog(string slotId, string sessionId, string workpieceNumber, string projectName, DateTime startedAtUtc)
        {
            _slotId = slotId ?? string.Empty;
            _sessionId = sessionId ?? string.Empty;
            _workpieceNumber = string.IsNullOrWhiteSpace(workpieceNumber) ? "未编号" : workpieceNumber;
            _projectName = projectName ?? string.Empty;
            _startedAtUtc = ToUtc(startedAtUtc);
        }

        /// <summary>在锁内追加原文；拒绝已封存或采集于本件开始前的证据，结束信号后的追加标记为收尾。</summary>
        public bool Append(long sequence, DateTime recordedAtUtc, string message, DateTime? evidenceCapturedAtUtc = null)
        {
            lock (_sync)
            {
                if (_sealedAtUtc.HasValue || (evidenceCapturedAtUtc.HasValue && ToUtc(evidenceCapturedAtUtc.Value) < _startedAtUtc))
                    return false;
                _entries.Add((sequence, ToUtc(recordedAtUtc), message ?? string.Empty, _endSignalAtUtc.HasValue));
                return true;
            }
        }

        /// <summary>保留首次工件结束信号时间但继续接收收尾日志；封存后不再修改边界。</summary>
        public void SetEndSignal(DateTime timestamp)
        {
            lock (_sync)
            {
                if (!_sealedAtUtc.HasValue && !_endSignalAtUtc.HasValue)
                    _endSignalAtUtc = ToUtc(timestamp);
            }
        }

        /// <summary>移除边界序号之后的记录，避免下一工件启动前的读数串入旧件；封存后不裁剪。</summary>
        public void TrimAfter(long boundary)
        {
            lock (_sync)
            {
                if (!_sealedAtUtc.HasValue)
                    _entries.RemoveAll(entry => entry.Sequence > boundary);
            }
        }

        /// <summary>仅首次调用冻结结束时间和原因，之后拒绝追加与边界修改。</summary>
        public void Seal(DateTime endUtc, string reason)
        {
            lock (_sync)
            {
                if (_sealedAtUtc.HasValue) return;
                _sealedAtUtc = ToUtc(endUtc);
                _sealReason = reason ?? string.Empty;
            }
        }

        /// <summary>在锁内按提交序号生成独立文本快照，每一行保留原文并添加本地时间及必要的收尾标记。</summary>
        public string Snapshot()
        {
            lock (_sync)
            {
                var text = new StringBuilder();
                AppendLines(text, _startedAtUtc, $"工件{_slotId} | SN：{_workpieceNumber} | 项目：{_projectName} | session：{_sessionId}");
                AppendLines(text, _startedAtUtc, "开始时间；时间格式：yyyy-MM-dd HH:mm:ss.fff（本机本地时间）；[结束后收尾]表示收到工件结束信号后追加的记录。");
                if (_endSignalAtUtc.HasValue)
                    AppendLines(text, _endSignalAtUtc.Value, "工件结束信号时间（正文以[结束后收尾]标识边界后的记录）");
                foreach (var entry in _entries.OrderBy(entry => entry.Sequence))
                    AppendLines(text, entry.RecordedAtUtc, entry.Message, entry.IsTail ? "[结束后收尾] " : string.Empty);
                if (_sealedAtUtc.HasValue)
                    AppendLines(text, _sealedAtUtc.Value, "周期结束时间；日志已封存；原因：" + _sealReason
                        + (_endSignalAtUtc.HasValue ? string.Empty : "；未记录正常工件结束信号，按中断或故障收尾。"));
                return text.ToString();
            }
        }

        /// <summary>为多行原文逐行添加相同本地时间前缀，保留中文、空行和消息内容。</summary>
        private static void AppendLines(StringBuilder text, DateTime timestampUtc, string message, string marker = "")
        {
            string time = timestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            foreach (string line in message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                text.Append(time).Append(' ').Append(marker).AppendLine(line);
        }

        /// <summary>统一比较与显示的时间基准；UTC参数未标注Kind时仍按UTC解释。</summary>
        private static DateTime ToUtc(DateTime timestamp)
        {
            return timestamp.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)
                : timestamp.ToUniversalTime();
        }
    }
}
