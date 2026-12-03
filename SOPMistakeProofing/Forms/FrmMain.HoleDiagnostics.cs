using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private int _diagnosticRefreshQueued;
        private int _diagnosticGridUpdateDepth;
        private bool? _diagnosticLayoutOffline;

        /// <summary>切换页签时同步诊断数据，由DataGridView正常绘制可见区域。</summary>
        private void DiagnosticTabs_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshHoleDiagnostics();
        }

        /// <summary>原因列填充剩余宽度，由表格处理纵向滚动条占用，避免多出横向滚动条。</summary>
        private void DiagnosticTable_SizeChanged(object sender, EventArgs e)
        {
            var table = sender as DataGridView ?? dgvWorkpieceA;
            if (table == dgvWorkpieceA && (_offlineVideoTestRunning || _offlineDualVideoMode || _preserveOfflineClosedLoopResult)) return;
            if (table.Columns.Count < 11) return;
            table.Columns[10].MinimumWidth = 120;
            table.Columns[10].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        /// <summary>合并后台刷新请求；在UI线程从当前周期读取状态，避免旧回调覆盖新件。</summary>
        private void RefreshHoleDiagnostics()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                if (Interlocked.Exchange(ref _diagnosticRefreshQueued, 1) != 0) return;
                try { BeginInvoke(new Action(() => { Interlocked.Exchange(ref _diagnosticRefreshQueued, 0); RefreshHoleDiagnostics(); })); }
                catch (InvalidOperationException) { Interlocked.Exchange(ref _diagnosticRefreshQueued, 0); }
                return;
            }
            var offline = _offlineVideoTestRunning || _offlineDualVideoMode || _preserveOfflineClosedLoopResult;
            if (_diagnosticLayoutOffline != offline)
            {
                var view = BeginDiagnosticGridUpdate(dgvWorkpieceA);
                try
                {
                    _diagnosticLayoutOffline = offline;
                    var widths = offline ? new[] {65,90,55,70,110,110,0,0,0,0,0,0} : new[] {72,0,0,0,0,0,58,58,58,58,120,78};
                    for (var i = 0; i < widths.Length; i++)
                    {
                        dgvWorkpieceA.Columns[i].Visible = widths[i] > 0;
                        if (widths[i] > 0) dgvWorkpieceA.Columns[i].Width = widths[i];
                    }
                    columnSopStepNo.HeaderText = offline ? "序号" : "孔位";
                    foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
                        if (item.Tag is SopActionItem action)
                            item.Cells[0].Value = offline ? ResolveAidtPhysicalSequence(action).ToString() : action.HoleId;
                    panelHoleDiagnostics.Visible = !offline;
                    DiagnosticTable_SizeChanged(dgvWorkpieceA, EventArgs.Empty);
                }
                finally { EndDiagnosticGridUpdate(dgvWorkpieceA, view); }
            }
            if (offline) return;
            SynchronizeWorkpieceBRows();
            RefreshDiagnosticTable(dgvWorkpieceA, "A", lblDiagnosticCycle);
            RefreshDiagnosticTable(dgvWorkpieceB, "B", lblDiagnosticCycleB);
            RefreshWorkpieceElapsedLabels();
        }

        /// <summary>在UI线程独立更新A/B整件用时，仅写变化的文字，定时更新不刷新孔位表或影响选择。</summary>
        private void RefreshWorkpieceElapsedLabels()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            string textA;
            string textB;
            lock (_sopSequenceSync)
            {
                _workpieceCycles.TryGetValue("A", out var cycleA);
                _workpieceCycles.TryGetValue("B", out var cycleB);
                var now = DateTime.UtcNow;
                textA = FormatWorkpieceElapsed(cycleA, now);
                textB = FormatWorkpieceElapsed(cycleB, now);
            }
            if (lblWorkpieceElapsedA.Text != textA) lblWorkpieceElapsedA.Text = textA;
            if (lblWorkpieceElapsedB.Text != textB) lblWorkpieceElapsedB.Text = textB;
        }

        /// <summary>PLC结束边沿优先于收尾时间；运行中实时计时，未收到结束的中断不显示为完整工件节拍。</summary>
        private static string FormatWorkpieceElapsed(WorkpieceCycleRuntimeState cycle, DateTime nowUtc)
        {
            if (cycle == null || cycle.StartTimestamp == default) return "整件耗时：—";
            var end = cycle.ActualPlcEndTimestamp;
            if (!cycle.PlcModeEnabled && !cycle.IsActive) end = cycle.PendingPlcResult?.EndTimestamp;
            if (!end.HasValue && !cycle.IsActive)
                return "整件耗时：—（已中断，缺少工件结束信号）";
            var seconds = ((end ?? nowUtc) - cycle.StartTimestamp).TotalSeconds;
            if (seconds < 0) return "整件耗时：—（起止时间异常）";
            if (!end.HasValue) return $"整件耗时：{seconds:0.0} s（进行中）";
            return $"整件耗时：{seconds:0.000} s" + (cycle.IsActive ? "（结束信号已到，等待结算）" : "（已结束）");
        }

        /// <summary>只在SOP配置变化时增删B的孔位行，保留已有选择、滚动和本工件诊断。</summary>
        private void SynchronizeWorkpieceBRows()
        {
            var actions = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().Where(item => item.Tag is SopActionItem)
                .Select(item => (SopActionItem)item.Tag).ToArray();
            var available = dgvWorkpieceB.Rows.Cast<DataGridViewRow>().Where(item => item.Tag is SopActionItem).ToList();
            var desired = new List<DataGridViewRow>();
            foreach (var action in actions)
            {
                var row = available.FirstOrDefault(item => string.Equals(((SopActionItem)item.Tag).HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                if (row == null)
                {
                    row = CreateSopGridRow(dgvWorkpieceB);
                    row.Cells[0].Value = action.HoleId;
                    row.Cells[1].Value = action.HoleId;
                }
                else available.Remove(row);
                row.Tag = action;
                desired.Add(row);
            }
            var present = dgvWorkpieceB.Rows.Cast<DataGridViewRow>().Where(item => item.Tag is SopActionItem).ToArray();
            if (present.SequenceEqual(desired)) return;
            var view = BeginDiagnosticGridUpdate(dgvWorkpieceB);
            try
            {
                foreach (var row in available) dgvWorkpieceB.Rows.Remove(row);
                var offset = dgvWorkpieceB.Rows.Count - desired.Count(row => row.DataGridView == dgvWorkpieceB);
                for (var index = 0; index < desired.Count; index++)
                {
                    var row = desired[index];
                    if (row.DataGridView == dgvWorkpieceB && row.Index == offset + index) continue;
                    if (row.DataGridView == dgvWorkpieceB) dgvWorkpieceB.Rows.Remove(row);
                    dgvWorkpieceB.Rows.Insert(offset + index, row);
                }
            }
            finally { EndDiagnosticGridUpdate(dgvWorkpieceB, view); }

        }

        /// <summary>只更新配置孔位的加工情况；未绑定动作仅保留日志和归档，不作为孔位插入A/B表格。</summary>
        private void RefreshDiagnosticTable(DataGridView table, string slot, Label statusLabel)
        {
            var currentItems = table.Rows.Cast<DataGridViewRow>().ToArray();
            var updates = new List<(DataGridViewRow Item, HoleDiagnosticRow Diagnostic)>();
            string cycleText;
            lock (_sopSequenceSync)
            {
                _workpieceCycles.TryGetValue(slot, out var cycle);
                var machine = GetWorkpieceStateMachine(slot);
                var missing = new HashSet<string>(machine.GetMissingHoleIds(), StringComparer.OrdinalIgnoreCase);
                var tentative = new HashSet<string>(machine.GetTentativeHoleIds(), StringComparer.OrdinalIgnoreCase);
                cycleText = cycle == null ? "等待启动"
                    : (cycle.PlcModeEnabled ? "PLC联合" : "仅视觉") + (cycle.IsActive ? " · 检测中" : " · 已结束，结果保留");
                if (cycle?.PlcModeEnabled == true && !cycle.ForceResultValidationEnabled) cycleText += " · 拉力未启用";
                if (cycle?.IsActive == true && cycle.SequenceAlarmResult != null) cycleText += " · NG已锁存，继续判定";
                foreach (var item in currentItems)
                {
                    if (!(item.Tag is SopActionItem action)) continue;
                    var entry = BuildHoleDiagnosticEntry(action, slot, cycle, machine, missing, tentative, false);
                    if (DiagnosticCellsChanged(item, entry.Diagnostic)) updates.Add((item, entry.Diagnostic));
                }
            }
            if (statusLabel.Text != cycleText) statusLabel.Text = cycleText;
            // 同内容轮询不触发单元格写入或布局，保留鼠标、选择与滚动位置。
            foreach (var update in updates) ApplyDiagnosticCells(update.Item, update.Diagnostic);

        }

        /// <summary>比较可见诊断与行提示，仅真实变化才更新原生控件；同时修复被旧状态路径改变的颜色。</summary>
        private static bool DiagnosticCellsChanged(DataGridViewRow item, HoleDiagnosticRow row)
        {
            if (item.Cells.Count < 12) return true;
            var cells = new[] { row.Visual, row.Timing, row.Force, row.Sequence };
            for (var index = 0; index < cells.Length; index++)
                if (GetSopCellText(item, index + 6) != cells[index].Text
                    || item.Cells[index + 6].Style.ForeColor != DiagnosticCellColor(cells[index].Tone)) return true;
            return GetSopCellText(item, 10) != row.Reason
                || GetSopCellText(item, 11) != FormatHoleTakt(row)
                || item.Cells[10].Style.ForeColor != Color.FromArgb(225, 235, 242)
                || item.Cells[0].ToolTipText != GetSopCellText(item, 1) + "：" + (row.Details ?? row.Reason);
        }

        /// <summary>界面与归档共用单孔诊断规则；结束快照按最终状态生成，不读取控件文字。</summary>
        private static HoleDiagnosticEntry BuildHoleDiagnosticEntry(SopActionItem action, string slot,
            WorkpieceCycleRuntimeState cycle, SopSequenceStateMachine machine, ISet<string> missing, ISet<string> tentative, bool finalized)
        {
            var entry = new HoleDiagnosticEntry { HoleId = action.HoleId, GunNumber = action.GetGunNumber(slot) };
            if (!action.Enabled || !HasObservationForWorkpiece(action, slot) || cycle == null)
            {
                var reason = !action.Enabled ? "已停用" : !HasObservationForWorkpiece(action, slot) ? "本工位ROI未配置" : "等待工件启动";
                entry.Diagnostic = new HoleDiagnosticRow
                {
                    Visual = new HoleDiagnosticCell { Text = "—" }, Timing = new HoleDiagnosticCell { Text = "—" },
                    Force = new HoleDiagnosticCell { Text = "—" }, Sequence = new HoleDiagnosticCell { Text = "—" }, Reason = reason, Details = reason
                };
                return entry;
            }
            cycle.HoleRivetingResults.TryGetValue(action.HoleId, out var evidence);
            entry.ActionId = evidence?.ActionId;
            entry.Diagnostic = HoleDiagnosticBuilder.Build(cycle.PlcModeEnabled, !finalized && cycle.IsActive,
                !missing.Contains(action.HoleId), cycle.DiagnosticVisualObservedHoles.Contains(action.HoleId),
                cycle.SequenceErrorHoleIds.Contains(action.HoleId) || tentative.Contains(action.HoleId),
                evidence != null ? cycle.SequenceCheckedActions.Contains(evidence.ActionId) : !missing.Contains(action.HoleId),
                machine.RequireSequenceCheck, evidence, sequenceDetail:
                    cycle.DiagnosticSequenceReasons.TryGetValue(action.HoleId, out var sequenceReason) ? sequenceReason : null,
                forceResultValidationEnabled: cycle.ForceResultValidationEnabled);
            PopulateHoleTakt(entry.Diagnostic, cycle, action.HoleId, evidence);
            return entry;
        }

        /// <summary>按真实完成时刻而非回执顺序计算节拍；首孔从工件启动计，重拉使用本次动作之前的完成时刻。</summary>
        private static void PopulateHoleTakt(HoleDiagnosticRow row, WorkpieceCycleRuntimeState cycle, string holeId, PlcRivetingActionResult evidence)
        {
            DateTime completed;
            DateTime previous;
            if (cycle.PlcModeEnabled)
            {
                if (evidence == null || (evidence.Status != PlcRivetingActionStatus.Ok && evidence.Status != PlcRivetingActionStatus.Ng)
                    || evidence.EndedAt < cycle.StartTimestamp) return;
                completed = evidence.EndedAt;
                previous = cycle.RivetingActions.Values.Where(action => !string.IsNullOrWhiteSpace(action.HoleId)
                        && (action.Status == PlcRivetingActionStatus.Ok || action.Status == PlcRivetingActionStatus.Ng)
                        && action.EndedAt >= cycle.StartTimestamp
                        && (action.EndedAt < completed || (action.EndedAt == completed && action.ActionId < evidence.ActionId)))
                    .Select(action => action.EndedAt).DefaultIfEmpty(cycle.StartTimestamp).Max();
            }
            else
            {
                if (!cycle.VisualHoleCompletionTimes.TryGetValue(holeId, out completed) || completed < cycle.StartTimestamp) return;
                previous = cycle.VisualHoleCompletionTimes.Where(pair => pair.Key != holeId && pair.Value <= completed)
                    .Select(pair => pair.Value).DefaultIfEmpty(cycle.StartTimestamp).Max();
            }
            row.TaktSeconds = (completed - previous).TotalSeconds;
            row.CompletedAtUtc = completed;
            row.Details += $"\r\n完成时刻：{completed.ToLocalTime():yyyy-MM-dd HH:mm:ss.fff}；节拍：{row.TaktSeconds:0.000}s（上一孔完成至本孔完成，首孔从工件开始计）。";
        }

        /// <summary>未完成孔保留空状态；完成孔以秒显示，并在提示中保存毫秒级完成时刻。</summary>
        private static string FormatHoleTakt(HoleDiagnosticRow row) => row.TaktSeconds.HasValue ? row.TaktSeconds.Value.ToString("0.000") : "—";

        /// <summary>生成独立未绑定动作行，保留枪号与动作号而不虚构所属孔位。</summary>
        private static HoleDiagnosticEntry BuildUnboundDiagnosticEntry(PlcRivetingActionResult action,
            WorkpieceCycleRuntimeState cycle, bool requireSequenceCheck, bool finalized)
        {
            var row = HoleDiagnosticBuilder.Build(cycle.PlcModeEnabled, !finalized && cycle.IsActive,
                false, false, false, false, requireSequenceCheck, action, true,
                forceResultValidationEnabled: cycle.ForceResultValidationEnabled);
            row.Reason += $"（枪{action.GunNumber}／动作{action.ActionId}）";
            return new HoleDiagnosticEntry { HoleId = $"枪{action.GunNumber}未绑定", GunNumber = action.GunNumber,
                ActionId = action.ActionId, IsUnbound = true, Diagnostic = row };
        }

        /// <summary>在周期锁内冻结完整诊断表，包含屏幕未滚动到的孔位和未绑定动作，后台无需访问活动状态。</summary>
        private WorkpieceDiagnosticReport CaptureWorkpieceDiagnosticReport(string slot, WorkpieceCycleRuntimeState cycle, WorkpieceCycleResult result)
        {
            var machine = cycle.DiagnosticStateMachine ?? GetWorkpieceStateMachine(slot);
            var missing = new HashSet<string>(machine.GetMissingHoleIds(), StringComparer.OrdinalIgnoreCase);
            missing.UnionWith(SplitConclusionHoleIds(result.PendingHoleId));
            var tentative = new HashSet<string>(machine.GetTentativeHoleIds(), StringComparer.OrdinalIgnoreCase);
            tentative.UnionWith(SplitConclusionHoleIds(result.SequenceErrorHoleIds));
            var report = new WorkpieceDiagnosticReport
            {
                WorkpieceSlotId = slot, WorkpieceNumber = cycle.WorkpieceNumber, ProjectName = cycle.DiagnosticProjectName ?? _currentProjectName,
                SessionId = cycle.ArtifactSessionId, StartedAtUtc = cycle.StartTimestamp, EndedAtUtc = result.EndTimestamp,
                Result = ResolveWorkpieceRecordingResultDirectoryName(result.Status),
                DetectionMode = cycle.PlcModeEnabled ? "plc_joint" : "visual_only", Conclusion = result.Reason,
                ForceResultValidationEnabled = cycle.ForceResultValidationEnabled,
                GunSignalStatistics = cycle.GunSignalStatistics.Values.OrderBy(item => item.GunNumber).Select(item => item.Snapshot()).ToList()
            };
            foreach (var action in cycle.RivetingActions.Values.Where(action => string.IsNullOrWhiteSpace(action.HoleId)).OrderBy(action => action.ActionId))
                report.Entries.Add(BuildUnboundDiagnosticEntry(action, cycle, machine.RequireSequenceCheck, true));
            var actions = cycle.DiagnosticActions ?? _runtimeContext?.CurrentProjectParameters?.SopActions ?? Enumerable.Empty<SopActionItem>();
            foreach (var action in actions.Where(action => action != null).OrderBy(ResolveAidtPhysicalSequence).ThenBy(action => action.StepNo))
                report.Entries.Add(BuildHoleDiagnosticEntry(action, slot, cycle, machine, missing, tentative, true));
            return report;
        }

        /// <summary>保留原SOP状态列作为现有叠加数据，新诊断列从索引6起，避免改变离线与叠加索引约定。</summary>
        private static void EnsureDiagnosticCells(DataGridViewRow item)
        {
            while (item.Cells.Count < 12) item.Cells.Add(new DataGridViewTextBoxCell { Value = "—" });
        }

        /// <summary>四项证据独立显示且可同时异常；完整原因通过行提示查看。</summary>
        private static void ApplyDiagnosticCells(DataGridViewRow item, HoleDiagnosticRow row)
        {
            EnsureDiagnosticCells(item);
            SetDiagnosticCell(item, 6, row.Visual);
            SetDiagnosticCell(item, 7, row.Timing);
            SetDiagnosticCell(item, 8, row.Force);
            SetDiagnosticCell(item, 9, row.Sequence);
            if (GetSopCellText(item, 10) != row.Reason) item.Cells[10].Value = row.Reason;
            if (GetSopCellText(item, 11) != FormatHoleTakt(row)) item.Cells[11].Value = FormatHoleTakt(row);
            var reasonColor = Color.FromArgb(225, 235, 242);
            if (item.Cells[10].Style.ForeColor != reasonColor) item.Cells[10].Style.ForeColor = reasonColor;
            var tooltip = GetSopCellText(item, 1) + "：" + (row.Details ?? row.Reason);
            SetSopGridTooltip(item, tooltip);
        }

        /// <summary>颜色辅助文字诊断，绿色通过、黄色视觉、蓝色起止、粉红拉力、红色顺序。</summary>
        private static void SetDiagnosticCell(DataGridViewRow item, int index, HoleDiagnosticCell cell)
        {
            if (GetSopCellText(item, index) != cell.Text) item.Cells[index].Value = cell.Text;
            var color = DiagnosticCellColor(cell.Tone);
            if (item.Cells[index].Style.ForeColor != color) item.Cells[index].Style.ForeColor = color;
        }

        /// <summary>比较与绘制使用相同颜色映射，避免无变化时误判为需要重绘。</summary>
        private static Color DiagnosticCellColor(HoleDiagnosticTone tone)
        {
            return tone == HoleDiagnosticTone.Ok ? Color.LimeGreen
                : tone == HoleDiagnosticTone.VisualWarning ? Color.Gold
                : tone == HoleDiagnosticTone.TimingWarning ? Color.DeepSkyBlue
                : tone == HoleDiagnosticTone.ForceWarning ? Color.HotPink
                : tone == HoleDiagnosticTone.SequenceWarning ? Color.Tomato : Color.Silver;
        }
    }
}
