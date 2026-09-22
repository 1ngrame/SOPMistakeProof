using System;
using System.Diagnostics;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Camera.Services;
using SOPMistakeProofing.Core.Replay;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        /// <summary>工件录像始终创建配套记录，周期外手动录像使用项目开关；不改变检测启停或采样频率。</summary>
        private void StartCameraRecordingWithReplay(HikvisionPreviewService preview, string filePath,
            int cameraIndex, string sessionId, ProjectParameters parameters, bool forceReplay = false)
        {
            ReplayFileCoordinator.WarningSink = ReportReplayRecordingWarning;
            preview.StartRecording(filePath, forceReplay || parameters.ProductionConfig.SaveAidtReplayDataEnabled,
                sessionId, "CAM" + cameraIndex, ReportReplayRecordingWarning);
        }

        /// <summary>把后台记录异常投递到现有日志，窗口关闭时只写诊断输出。</summary>
        private void ReportReplayRecordingWarning(string message)
        {
            Trace.TraceWarning(message);
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    if (!IsDisposed && !Disposing) AppendLog(message);
                }));
            }
            catch (InvalidOperationException) { /* 退出窗口与后台告警竞态不影响保存任务。 */ }
        }
    }
}
