using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Camera.Services;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;
using SOPMistakeProofing.Core.Replay;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        /// <summary>保存结束信号时冻结的原图及当时孔位坐标，最终状态在结算后填入。</summary>
        private sealed class WorkpieceEndSnapshot
        {
            public Bitmap Frame { get; set; }
            public DateTime CapturedAtUtc { get; set; }
            public Size SourceSize { get; set; }
            public List<SopHoleOverlayItem> Holes { get; set; } = new List<SopHoleOverlayItem>();
        }

        /// <summary>按开始日期创建结果分类目录，未结算工件暂存Invalid，结束后等待JSONL封口再整体归档。</summary>
        private string EnsureWorkpieceArtifactDirectory(ProjectParameters parameters, string slotId, WorkpieceCycleRuntimeState cycle)
        {
            if (!string.IsNullOrEmpty(cycle.ArtifactDirectory)) return cycle.ArtifactDirectory;
            var dateDirectory = BuildDatedMediaDirectoryPath(parameters.ProductionConfig.SaveVideoPath, "Recordings", cycle.StartTimestamp.ToLocalTime());
            foreach (var category in new[] { "OK", "NG", "Invalid" }) Directory.CreateDirectory(Path.Combine(dateDirectory, category));
            var directory = Path.Combine(dateDirectory, "Invalid",
                BuildWorkpieceArtifactFolderName(cycle.WorkpieceNumber, slotId, cycle.StartTimestamp, cycle.ArtifactSessionId));
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "cycle.json"), JsonConvert.SerializeObject(new
            {
                sessionId = cycle.ArtifactSessionId, workpiece = slotId, workpieceNumber = cycle.WorkpieceNumber, startedAtUtc = cycle.StartTimestamp, status = "PENDING",
                detectionMode = cycle.PlcModeEnabled ? "plc_joint" : "visual_only",
                forceResultValidationEnabled = cycle.ForceResultValidationEnabled
            }, Formatting.Indented));
            cycle.ArtifactDirectory = directory;
            return directory;
        }

        /// <summary>编号便于检索，时间、工位及会话号防重名；非法路径字符替换且完整原值保留在报告中。</summary>
        private static string BuildWorkpieceArtifactFolderName(string workpieceNumber, string slotId, DateTime startedAtUtc, string sessionId)
        {
            var invalid = new HashSet<char>(Path.GetInvalidFileNameChars());
            var safeNumber = new string((workpieceNumber ?? string.Empty).Trim()
                .Select(character => invalid.Contains(character) || char.IsControl(character) ? '_' : character).Take(40).ToArray()).Trim(' ', '.');
            if (string.IsNullOrWhiteSpace(safeNumber)) safeNumber = "未编号";
            return "工件_" + safeNumber + "_" + startedAtUtc.ToLocalTime().ToString("HHmmss_fff") + "_" + slotId + "_" + sessionId;
        }

        /// <summary>清屏前冻结所属两路最新解码图及孔位位置；无图或旧件图明确记错，不伪造截图。</summary>
        private void CaptureWorkpieceEndSnapshots(string slotId, WorkpieceCycleRuntimeState cycle)
        {
            if (cycle.EndCaptureAttempted || cycle.ArtifactsFinalized || string.IsNullOrEmpty(cycle.ArtifactDirectory)) return;
            cycle.EndCaptureAttempted = true;
            var parameters = _runtimeContext.CurrentProjectParameters;
            foreach (var camera in parameters.Cameras.Where(item => item != null && item.Enabled
                && string.Equals(item.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase)))
            {
                var index = GetCameraIndex(camera.CameraId);
                Bitmap frame = null;
                try
                {
                    if (!_multiCameraPreviews.TryGetValue(index, out var preview)) throw new InvalidOperationException("相机预览通道不存在。");
                    frame = preview.CaptureLatestFrameBitmap(out var capturedAtUtc);
                    if (capturedAtUtc < cycle.StartTimestamp) throw new InvalidOperationException("最新图像早于本件开始，拒绝使用旧件图像。");
                    Size size;
                    lock (_cameraViewportSync) _cameraSourceSizes.TryGetValue(index, out size);
                    var snapshot = new WorkpieceEndSnapshot { Frame = frame, CapturedAtUtc = capturedAtUtc,
                        SourceSize = size.Width > 0 && size.Height > 0 ? size : frame.Size };
                    if (_latestLiveHolePolygons.TryGetValue(camera.CameraId, out var polygons) && polygons != null)
                        snapshot.Holes = polygons.Select(pair => new SopHoleOverlayItem
                        { HoleId = pair.Key, Polygon = pair.Value.ToArray() }).ToList();
                    if (snapshot.Holes.Count == 0) cycle.ArtifactErrors.Add(camera.CameraId + "没有结束时孔位映射；截图只保留原图和文字缺孔清单。");
                    cycle.EndSnapshots[index] = snapshot;
                    frame = null;
                }
                catch (Exception exception)
                {
                    var error = camera.CameraId + "结束效果图捕获失败：" + exception.Message;
                    cycle.ArtifactErrors.Add(error);
                    AppendWorkpieceLog(slotId, error);
                }
                finally { frame?.Dispose(); }
            }
        }

        /// <summary>为未正常结束的旧件保存异常归档；仅记录文件，不新增计数或PLC反馈。</summary>
        private void SaveInterruptedWorkpieceArtifacts(string slotId, WorkpieceCycleRuntimeState cycle, string reason, DateTime endedAtUtc)
        {
            SaveWorkpieceArtifacts(slotId, cycle, cycle.PendingPlcResult ?? new WorkpieceCycleResult
            {
                WorkpieceSlotId = slotId, StartTimestamp = cycle.StartTimestamp, EndTimestamp = endedAtUtc,
                Status = WorkpieceCycleStatus.Invalid, Reason = reason, IsVisualOnly = !cycle.PlcModeEnabled
            });
        }

        /// <summary>冻结最终孔位结论后后台保存PNG及周期清单，旧周期任务不读取新周期状态或阻塞PLC反馈。</summary>
        private void SaveWorkpieceArtifacts(string slotId, WorkpieceCycleRuntimeState cycle, WorkpieceCycleResult result, int? recordHoleCount = null)
        {
            lock (_sopSequenceSync) LogPlcGunSignalStatistics(slotId, cycle);
            if (cycle.ArtifactsFinalized) return;
            cycle.CycleLog ??= new WorkpieceCycleLog(slotId, cycle.ArtifactSessionId, cycle.WorkpieceNumber,
                cycle.DiagnosticProjectName ?? _currentProjectName, cycle.StartTimestamp);
            cycle.CycleLog.Append(System.Threading.Interlocked.Increment(ref _displayLogSequence), DateTime.UtcNow,
                "最终结论：" + result.Status + "；" + result.Reason);
            if (string.IsNullOrEmpty(cycle.ArtifactDirectory))
            {
                cycle.ArtifactsFinalized = true;
                if (!cycle.DeferCycleLogSeal) SealWorkpieceCycleLog(cycle, result.EndTimestamp, result.Reason);
                SaveFallbackWorkpieceCycleLog(slotId, cycle);
                if (recordHoleCount.HasValue) SaveMissingHoleCycleRecord(result, recordHoleCount.Value, cycle.SavedRecordingPaths.ToArray());
                return;
            }
            WorkpieceDiagnosticReport diagnosticReport;
            lock (_sopSequenceSync) diagnosticReport = CaptureWorkpieceDiagnosticReport(slotId, cycle, result);
            foreach (var entry in diagnosticReport.Entries)
                cycle.CycleLog.Append(System.Threading.Interlocked.Increment(ref _displayLogSequence), DateTime.UtcNow,
                    "结束诊断 " + entry.HoleId + "：" + entry.Diagnostic.Details);
            if (!cycle.DeferCycleLogSeal) SealWorkpieceCycleLog(cycle, result.EndTimestamp, result.Reason);
            CaptureWorkpieceEndSnapshots(slotId, cycle);
            cycle.ArtifactsFinalized = true;
            var missing = new HashSet<string>(GetWorkpieceStateMachine(slotId).GetMissingHoleIds(), StringComparer.OrdinalIgnoreCase);
            missing.UnionWith((result.PendingHoleId ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            var abnormal = new HashSet<string>(cycle.SequenceErrorHoleIds, StringComparer.OrdinalIgnoreCase);
            abnormal.UnionWith((result.SequenceErrorHoleIds ?? string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            abnormal.UnionWith(cycle.HoleRivetingResults.Where(pair => pair.Value.Status != PlcRivetingActionStatus.Ok).Select(pair => pair.Key));
            foreach (var snapshot in cycle.EndSnapshots.Values)
                foreach (var hole in snapshot.Holes)
                    hole.State = missing.Contains(hole.HoleId) || abnormal.Contains(hole.HoleId)
                        ? SopHoleOverlayState.Abnormal : SopHoleOverlayState.Completed;
            var snapshots = cycle.EndSnapshots.ToArray();
            cycle.EndSnapshots.Clear(); // 后台任务独占Bitmap，下一件和退出流程不再释放同一图像。
            var directory = cycle.ArtifactDirectory;
            var errors = cycle.ArtifactErrors.ToList();
            var videos = cycle.SavedRecordingPaths.ToArray();
            var status = ResolveWorkpieceRecordingResultDirectoryName(result.Status);
            var detectionMode = cycle.PlcModeEnabled ? "plc_joint" : "visual_only";
            var modeDescription = cycle.PlcModeEnabled ? "PLC联合判定：视觉、拉铆起止及拉力验证" : "仅视觉检测，不含PLC起止及拉力验证";
            var sourceDirectory = directory;
            var parent = Directory.GetParent(sourceDirectory);
            // 兼容当前会话的旧日期直属目录，所有新周期从Invalid暂存目录起录。
            var dateDirectory = new[] { "OK", "NG", "Invalid" }.Contains(parent.Name, StringComparer.OrdinalIgnoreCase)
                ? parent.Parent.FullName : parent.FullName;
            var targetDirectory = Path.Combine(dateDirectory, result.Status == WorkpieceCycleStatus.Invalid ? "Invalid" : status,
                Path.GetFileName(sourceDirectory));
            var reason = result.Reason;
            var start = cycle.StartTimestamp;
            var end = result.EndTimestamp;
            var project = _currentProjectName;
            var sessionId = cycle.ArtifactSessionId;
            var missingText = missing.Count == 0 ? "无" : string.Join("、", missing.OrderBy(id => id));
            var abnormalText = abnormal.Count == 0 ? "无" : string.Join("、", abnormal.OrderBy(id => id));
            ReplayFileCoordinator.TrackArtifact(Task.Run(async () =>
            {
                var pictures = new List<string>();
                var diagnosticFiles = new List<string>();
                try
                {
                    // PLC结束路径在完成最后一次结果写入后封口；保留旧件对象，不从当前工位取下一件日志。
                    await cycle.CycleLogReady.Task.ConfigureAwait(false);
                    // 等待本件全部分段JSONL释放文件句柄；不等待或阻塞主线程PLC反馈。
                    try { await ReplayFileCoordinator.WaitForCloseAsync(videos).ConfigureAwait(false); }
                    catch (Exception exception)
                    {
                        errors.Add("JSONL收尾异常：" + exception.Message);
                        ReportReplayRecordingWarning("工件" + slotId + " JSONL收尾异常：" + exception.Message);
                    }
                    if (!string.Equals(sourceDirectory, targetDirectory, StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            var dateRoot = Path.GetFullPath(dateDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                            if (!Path.GetFullPath(sourceDirectory).StartsWith(dateRoot, StringComparison.OrdinalIgnoreCase)
                                || !Path.GetFullPath(targetDirectory).StartsWith(dateRoot, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidOperationException("工件目录归档路径超出所属日期目录。");
                            Directory.CreateDirectory(Path.GetDirectoryName(targetDirectory));
                            Directory.Move(sourceDirectory, targetDirectory);
                            directory = targetDirectory;
                            videos = videos.Select(path => string.Equals(Path.GetDirectoryName(path), sourceDirectory, StringComparison.OrdinalIgnoreCase)
                                ? Path.Combine(directory, Path.GetFileName(path)) : path).ToArray();
                            lock (_sopSequenceSync)
                            {
                                cycle.ArtifactDirectory = directory;
                                cycle.SavedRecordingPaths.Clear();
                                cycle.SavedRecordingPaths.AddRange(videos);
                            }
                        }
                        catch (Exception exception)
                        {
                            var error = "结果目录归档失败，文件保留在 " + sourceDirectory + "：" + exception.Message;
                            errors.Add(error);
                            ReportReplayRecordingWarning(error);
                        }
                    }
                    foreach (var pair in snapshots)
                    {
                        var imagePath = Path.Combine(directory, "CAM" + pair.Key + "_结束效果.png");
                        try
                        {
                            var details = modeDescription + "\n未完成/未确认孔位：" + missingText + "\n异常/顺序错误孔位：" + abnormalText
                                + "\n绿色：完成；红色：未完成或异常。结束原图叠加本周期最后有效定位。"
                                + "\n图像接收时间：" + pair.Value.CapturedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff")
                                + "；结束时间：" + end.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff")
                                + "\n" + reason + (pair.Value.Holes.Count == 0 ? "\n本路无有效孔位定位，不能根据轮廓判断漏孔。" : string.Empty);
                            WorkpieceEndSnapshotRenderer.Save(pair.Value.Frame, pair.Value.Holes, pair.Value.SourceSize,
                                "工件" + slotId + " / CAM" + pair.Key + " / " + status, details, imagePath);
                            pictures.Add(imagePath);
                        }
                        catch (Exception exception) { errors.Add("CAM" + pair.Key + "结束效果图保存失败：" + exception.Message); }
                    }
                    try { diagnosticFiles.AddRange(WorkpieceDiagnosticReportWriter.Save(directory, diagnosticReport)); }
                    catch (Exception exception)
                    {
                        var error = "孔位诊断表保存失败：" + exception.Message;
                        errors.Add(error);
                        ReportReplayRecordingWarning("工件" + slotId + " " + error);
                    }
                    string cycleLogFile = null;
                    try { cycleLogFile = WriteWorkpieceCycleLogFile(directory, cycle.CycleLog, errors); }
                    catch (Exception exception)
                    {
                        errors.Add("工件周期日志保存失败：" + exception.Message);
                        ReportReplayRecordingWarning("工件" + slotId + "周期日志保存失败：" + exception.Message);
                    }
                    var manifest = new { sessionId, project, workpiece = slotId, workpieceNumber = diagnosticReport.WorkpieceNumber, startedAtUtc = start, endedAtUtc = end,
                        status, detectionMode, forceResultValidationEnabled = diagnosticReport.ForceResultValidationEnabled,
                        reason, missingHoles = missing.ToArray(), abnormalHoles = abnormal.ToArray(),
                        cycleLogFile, diagnosticFiles, videos, replayFiles = videos.Select(path => path + ".aidt.jsonl").ToArray(), snapshots = pictures,
                        imageCapturedAtUtc = snapshots.ToDictionary(pair => "CAM" + pair.Key, pair => pair.Value.CapturedAtUtc), errors };
                    var path = Path.Combine(directory, "cycle.json");
                    File.WriteAllText(path + ".tmp", JsonConvert.SerializeObject(manifest, Formatting.Indented));
                    File.Move(path + ".tmp", path, true);
                    foreach (var error in errors) AppendDiagnosticLog("工件" + slotId + "归档 " + directory + "：" + error);
                }
                catch (Exception exception) { AppendDiagnosticLog("工件归档保存失败 " + directory + "：" + exception.Message); }
                finally
                {
                    foreach (var pair in snapshots) pair.Value.Frame.Dispose();
                    // 使用实际归档路径写入统计；移动失败时仍能追溯原目录，不记录不存在的目标路径。
                    if (recordHoleCount.HasValue)
                        SaveMissingHoleCycleRecord(result, recordHoleCount.Value, videos, project);
                }
            }));
            AppendWorkpieceLog(slotId, "本件录像、JSONL、诊断表、工件周期.log及结束效果图归档目录（后台收尾中）：" + targetDirectory);
        }

        /// <summary>将封口的UTF-8日志原子写入实际归档目录，目录移动失败时路径仍指向保留下来的文件。</summary>
        private static string WriteWorkpieceCycleLogFile(string directory, WorkpieceCycleLog log, IReadOnlyList<string> errors)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "工件周期.log");
            var text = log.Snapshot();
            if (errors.Count > 0) text += Environment.NewLine + "归档阶段诊断：" + Environment.NewLine + string.Join(Environment.NewLine, errors);
            File.WriteAllText(path + ".tmp", text, new UTF8Encoding(true));
            File.Move(path + ".tmp", path, true);
            return path;
        }

        /// <summary>录像目录不可用时仍在程序Log/Workpieces下保存单件日志；写盘失败只告警，不干扰PLC结果。</summary>
        private void SaveFallbackWorkpieceCycleLog(string slotId, WorkpieceCycleRuntimeState cycle)
        {
            var directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Log", "Workpieces",
                cycle.StartTimestamp.ToLocalTime().ToString("yyyyMMdd"),
                BuildWorkpieceArtifactFolderName(cycle.WorkpieceNumber, slotId, cycle.StartTimestamp, cycle.ArtifactSessionId));
            ReplayFileCoordinator.TrackArtifact(Task.Run(async () =>
            {
                try
                {
                    await cycle.CycleLogReady.Task.ConfigureAwait(false);
                    WriteWorkpieceCycleLogFile(directory, cycle.CycleLog, new[] { "录像归档目录不可用，独立日志保存于备用目录。" });
                }
                catch (Exception exception) { ReportReplayRecordingWarning("工件周期日志备用保存失败：" + exception.Message); }
            }));
            AppendWorkpieceLog(slotId, "本件独立日志备用目录（后台保存中）：" + directory);
        }
    }
}
