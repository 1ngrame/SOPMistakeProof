using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private const int MaximumDisplayLogLines = 2000;
        private readonly object _summaryLogSync = new object();
        private readonly Queue<string> _pendingSummaryLines = new Queue<string>();
        private bool _summaryFlushPending;

        /// <summary>公共运行信息通过统一入口先落盘，再按显示规则进入整体日志。</summary>
        private void AppendLog(string message) => AppendWorkpieceLog(null, message);

        /// <summary>提交时立即捕获周期日志和完整文件日志，UI过滤、排队和窗体销毁均不影响历史证据。</summary>
        private void AppendWorkpieceLog(string workpieceSlotId, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            var slotId = string.Equals(workpieceSlotId, "A", StringComparison.OrdinalIgnoreCase) ? "A"
                : string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? "B" : string.Empty;
            CaptureWorkpieceCycleLog(slotId, System.Threading.Interlocked.Increment(ref _displayLogSequence), message);
            LogHelper.Info(message);
            if (IsDisposed || Disposing || !ShouldDisplaySummaryLog(slotId, message)) return;
            var prefix = slotId.Length > 0 ? "[工件" + slotId + "] " : string.Empty;
            // 一条异常的堆栈可能包含多行，逐行限长确保前台内存和控件文本都有上限。
            var text = "[" + DateTime.Now.ToString("MM-dd_HH:mm:ss:fff") + "] " + prefix + message;
            lock (_summaryLogSync)
            {
                foreach (var line in text.Replace("\r", string.Empty).Split('\n'))
                    _pendingSummaryLines.Enqueue(line.Length > 2000 ? line.Substring(0, 2000) + "…" : line);
                while (_pendingSummaryLines.Count > MaximumDisplayLogLines) _pendingSummaryLines.Dequeue();
            }
            ScheduleSummaryLogFlush();
        }

        /// <summary>明确筛选工件生命周期和设备异常；逐动作、PLC成功读写及视觉回执始终只写文件。</summary>
        private static bool ShouldDisplaySummaryLog(string slotId, string message)
        {
            if (message.Contains("读取成功") || message.Contains("写入成功")
                || message.StartsWith("枪", StringComparison.Ordinal) || message.StartsWith("近孔组合分配", StringComparison.Ordinal)
                || message.Contains("AIDT返回目标") || message.Contains("AIDT返回结果")
                || message.Contains("AIDT离线读图回执") || message.Contains("枪嘴SOP：")
                || message.StartsWith("周期枪信号统计", StringComparison.Ordinal)
                || message.StartsWith("统计为软件实际采样", StringComparison.Ordinal)) return false;
            if (slotId.Length == 0) return true;
            return message.Contains("视觉心跳") || message.Contains("周期开始：") || message.Contains("周期结束：") || message.Contains("周期异常终止：")
                || message.Contains("自动周期已结束：") || message.Contains("收到新的PLC启动信号")
                || message.Contains("开始被拒绝：") || message.Contains("开始信号被拒绝：")
                || message.Contains("人工开始失败：") || message.Contains("人工结束失败：")
                || message.Contains("连接成功") || message.Contains("连接失败") || message.Contains("轮询异常")
                || message.Contains("读取失败") || message.Contains("读取或解析失败") || message.Contains("写入失败")
                || message.Contains("清零失败") || message.Contains("通讯未启动") || message.Contains("轮询已启动")
                || message.Contains("预览断线") || message.Contains("双相机不完整") || message.Contains("相机组启动失败")
                || message.Contains("相机组配置不完整") || message.Contains("工件SN地址未配置")
                || message.Contains("录像启动失败") || message.Contains("录像停止失败") || message.Contains("录像目录创建失败")
                || (message.StartsWith("顺序NG：", StringComparison.Ordinal) && message.Contains("已停止后续拉铆判定"));
        }

        /// <summary>多个日志提交共用一次UI回调；构造阶段尚未创建句柄时保留有界队列。</summary>
        private void ScheduleSummaryLogFlush()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            lock (_summaryLogSync)
            {
                if (_summaryFlushPending || _pendingSummaryLines.Count == 0) return;
                _summaryFlushPending = true;
            }
            try { BeginInvoke(new Action(FlushSummaryLog)); }
            catch (InvalidOperationException)
            {
                lock (_summaryLogSync) _summaryFlushPending = false;
            }
        }

        /// <summary>在UI线程一次追加一批摘要并裁剪旧行，避免每条PLC消息分别刷新文本控件。</summary>
        private void FlushSummaryLog()
        {
            string[] pending;
            lock (_summaryLogSync)
            {
                pending = _pendingSummaryLines.ToArray();
                _pendingSummaryLines.Clear();
                _summaryFlushPending = false;
            }
            if (IsDisposed || Disposing || txt_SystemLog == null || txt_SystemLog.IsDisposed || pending.Length == 0) return;
            txt_SystemLog.AppendText(string.Join(Environment.NewLine, pending) + Environment.NewLine);
            var lines = txt_SystemLog.Lines;
            if (lines.Length > MaximumDisplayLogLines + 1)
            {
                txt_SystemLog.Lines = lines.Skip(lines.Length - MaximumDisplayLogLines - 1).ToArray();
                txt_SystemLog.SelectionStart = txt_SystemLog.TextLength;
                txt_SystemLog.ScrollToCaret();
            }
        }

        /// <summary>句柄首次建立或重建后补送构造期间已落盘的摘要，避免在后台线程创建控件句柄。</summary>
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            lock (_summaryLogSync) _summaryFlushPending = false;
            ScheduleSummaryLogFlush();
        }

        /// <summary>逐帧及内部诊断直接落盘，不进入前台摘要队列。</summary>
        private static void AppendDiagnosticLog(string message)
        {
            if (!string.IsNullOrWhiteSpace(message)) LogHelper.Info(message);
        }

        /// <summary>后台公共信息与UI线程信息共用同一落盘和摘要队列入口。</summary>
        private void AppendLogThreadSafe(string message) => AppendWorkpieceLog(null, message);
    }
}
