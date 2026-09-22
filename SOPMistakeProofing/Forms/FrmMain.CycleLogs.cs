using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SOPMistakeProofing.Core.Detection.Services;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private readonly object _cycleLogSync = new object();
        private readonly Dictionary<string, WorkpieceCycleLog> _activeCycleLogs = new Dictionary<string, WorkpieceCycleLog>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<(long Sequence, DateTime Time, string Message)>> _cycleLogPrelude
            = new Dictionary<string, List<(long, DateTime, string)>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>在日志产生线程捕获时间及周期归属，避免UI排队、显示清空或截断影响独立日志。</summary>
        private void CaptureWorkpieceCycleLog(string slotId, long sequence, string message, DateTime? evidenceCapturedAtUtc = null)
        {
            if ((slotId != "A" && slotId != "B") || string.IsNullOrWhiteSpace(message)) return;
            var now = DateTime.UtcNow;
            lock (_cycleLogSync)
            {
                if (!_cycleLogPrelude.TryGetValue(slotId, out var recent))
                    _cycleLogPrelude[slotId] = recent = new List<(long, DateTime, string)>();
                if (!evidenceCapturedAtUtc.HasValue) recent.Add((sequence, now, message));
                // 仅启动前导使用短环形缓冲；正式周期日志不裁剪，避免丢失中途诊断。
                if (recent.Count > 512) recent.RemoveRange(0, recent.Count - 512);
                if (_activeCycleLogs.TryGetValue(slotId, out var log))
                    log.Append(sequence, now, message, evidenceCapturedAtUtc);
            }
        }

        /// <summary>在归档旧件之前冻结本次启动轮询的原始读数，旧件收尾文字不会复制到新件。</summary>
        private (long Sequence, DateTime Time, string Message)[] CaptureCycleLogPrelude(string slotId, long boundary)
        {
            lock (_cycleLogSync)
                return _cycleLogPrelude.TryGetValue(slotId, out var entries)
                    ? entries.Where(entry => entry.Sequence > boundary).ToArray()
                    : Array.Empty<(long, DateTime, string)>();
        }

        /// <summary>接受工件开始后安装独立会话，带入开始信号和SN读数；目录名中的唯一会话号区分同号重检。</summary>
        private void BeginWorkpieceCycleLog(string slotId, WorkpieceCycleRuntimeState cycle,
            (long Sequence, DateTime Time, string Message)[] prelude)
        {
            var log = new WorkpieceCycleLog(slotId, cycle.ArtifactSessionId, cycle.WorkpieceNumber,
                cycle.DiagnosticProjectName ?? _currentProjectName, cycle.StartTimestamp);
            lock (_cycleLogSync)
            {
                cycle.CycleLog = log;
                _activeCycleLogs[slotId] = log;
                foreach (var entry in prelude) log.Append(entry.Sequence, entry.Time, entry.Message);
            }
        }

        /// <summary>把有明确工位归属的内部诊断同时写入历史文件和当前周期，保持原有UI日志简洁。</summary>
        private void AppendWorkpieceDiagnosticLog(string slotId, string message, DateTime? evidenceCapturedAtUtc = null)
        {
            CaptureWorkpieceCycleLog(slotId, Interlocked.Increment(ref _displayLogSequence), message, evidenceCapturedAtUtc);
            AppendDiagnosticLog(message);
        }

        /// <summary>使用相机配置路由诊断，不根据中文消息内容猜测工件；离线测试不混入生产周期。</summary>
        private void AppendCameraDiagnosticLog(string cameraId, string message, DateTime? capturedAtUtc = null)
        {
            var slotId = _offlineVideoTestRunning ? null : FindConfiguredCamera(GetCameraIndex(cameraId))?.WorkpieceSlotId;
            AppendWorkpieceDiagnosticLog(slotId, message, capturedAtUtc);
        }

        /// <summary>封口当前对象并唤醒归档任务，后台只读取本件快照；重复结束不会改写旧件内容。</summary>
        private void SealWorkpieceCycleLog(WorkpieceCycleRuntimeState cycle, DateTime endedAtUtc, string reason)
        {
            cycle.CycleLog?.Seal(endedAtUtc, reason);
            cycle.CycleLogReady.TrySetResult(true);
        }
    }
}
