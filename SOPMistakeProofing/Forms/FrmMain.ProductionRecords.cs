using System;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private DateTime _dailyStatisticsDate;
        private string _dailyStatisticsProject;
        private WorkResultStatisticsSnapshot _dailyStatisticsSnapshot;
        private DateTime _dailyStatisticsRetryAfterUtc;
        private string _dailyStatisticsError;

        /// <summary>独立于相机和PLC的日历检查；跨日立即换当天区间，读取失败则限频重试。</summary>
        private void DailyProductionStatisticsTimer_Tick(object sender, EventArgs e)
        {
            if (IsDisposed || Disposing) return;
            RefreshWorkpieceElapsedLabels();
            if (_dailyStatisticsDate != DateTime.Today || _dailyStatisticsProject != (_currentProjectName ?? string.Empty)
                || (_dailyStatisticsSnapshot == null && DateTime.UtcNow >= _dailyStatisticsRetryAfterUtc))
                RefreshDailyProductionStatistics(DateTime.Now);
        }

        /// <summary>以本机自然日的两端分别转UTC查询，重启/切换项目恢复当天计数，历史和跨日进行中的工件不清除。</summary>
        private void RefreshDailyProductionStatistics(DateTime localNow)
        {
            if (IsDisposed || Disposing) return;
            if (IsHandleCreated && InvokeRequired)
            {
                BeginInvoke(new Action(() => RefreshDailyProductionStatistics(localNow)));
                return;
            }
            _dailyStatisticsDate = localNow.Date;
            _dailyStatisticsProject = _currentProjectName ?? string.Empty;
            var start = DateTime.SpecifyKind(localNow.Date, DateTimeKind.Local);
            try
            {
                _dailyStatisticsSnapshot = new ProductionRecordRepository().QueryStatistics(
                    start.ToUniversalTime(), start.AddDays(1).ToUniversalTime(), _dailyStatisticsProject);
                _dailyStatisticsError = null;
            }
            catch (Exception exception)
            {
                _dailyStatisticsSnapshot = null;
                _dailyStatisticsRetryAfterUtc = DateTime.UtcNow.AddSeconds(30);
                if (_dailyStatisticsError != exception.Message)
                    AppendLog("当天生产计数读取失败：" + exception.Message);
                _dailyStatisticsError = exception.Message;
            }
            ApplyDailyProductionCounts();
        }

        /// <summary>使用数据库快照显示当天数量；读取失败显示未知，避免把失败或昨日缓存伪装成当天零产量。</summary>
        private void ApplyDailyProductionCounts()
        {
            lbl_OKCount.Text = _dailyStatisticsSnapshot?.CorrectCount.ToString() ?? "—";
            lbl_NGCount.Text = _dailyStatisticsSnapshot?.IncorrectCount.ToString() ?? "—";
            lbl_ErrorCount.Text = _dailyStatisticsSnapshot?.DetectionExceptionCount.ToString() ?? "—";
        }

        /// <summary>只有PLC在线启动且收到真实结束边沿才计一件；使用原始边沿时刻，数据库以会话号防止重复计数。</summary>
        private void SavePlcProductionRecord(WorkpieceCycleRuntimeState cycle, WorkpieceCycleResult result)
        {
            if (cycle == null || result?.Accepted != true || !cycle.PlcModeEnabled || !cycle.StartedByPlc
                || !cycle.ActualPlcEndTimestamp.HasValue || cycle.ProductionRecordSaved) return;
            try
            {
                new ProductionRecordRepository().Save(new ProductionRecord
                {
                    SessionId = cycle.ArtifactSessionId,
                    SlotId = result.WorkpieceSlotId,
                    ProjectName = cycle.DiagnosticProjectName,
                    WorkpieceNumber = cycle.WorkpieceNumber,
                    StartTimestampUtc = cycle.StartTimestamp,
                    EndTimestampUtc = cycle.ActualPlcEndTimestamp.Value,
                    Status = result.Status == WorkpieceCycleStatus.Ok ? "OK" : result.Status == WorkpieceCycleStatus.Ng ? "NG" : "Invalid",
                    Reason = result.Reason
                });
                cycle.ProductionRecordSaved = true;
                RefreshCurrentProjectStatistics();
                AppendWorkpieceLog(result.WorkpieceSlotId,
                    $"生产记录已保存：工件{cycle.WorkpieceNumber}，节拍{(cycle.ActualPlcEndTimestamp.Value - cycle.StartTimestamp).TotalSeconds:0.000}s。");
            }
            catch (Exception exception)
            {
                // 数据异常必须可见，不能以界面计数冒充数据库落盘成功。
                AppendWorkpieceLog(result.WorkpieceSlotId, "生产数据库保存失败：" + exception.Message);
                ReportReplayRecordingWarning("生产数据库保存失败：" + exception.Message);
            }
        }
    }
}
