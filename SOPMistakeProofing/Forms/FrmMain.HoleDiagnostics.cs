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
        private bool? _diagnosticLayoutOffline;
        private readonly Dictionary<string, string> _displayedDiagnosticCycleKeys = new Dictionary<string, string>();
        /// <summary>以工位、周期及动作号标识稳定行，避免刷新时重新插入同一动作。</summary>
        private sealed class UnboundDiagnosticTag { public string Key { get; set; } }

        /// <summary>切换同级页签时刷新对应工件并补绘整表，不依赖数据变化或鼠标逐行点击。</summary>
        private void DiagnosticTabs_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshHoleDiagnostics();
            if (tabControl1.SelectedTab == tabPage1) listView1.RequestFullRowRedraw();
            else if (tabControl1.SelectedTab == tabPageWorkpieceB) listViewWorkpieceB.RequestFullRowRedraw();
        }

        /// <summary>按各表格自身宽度分配原因列；A/B使用固定父容器和独立原生控件。</summary>
        private void DiagnosticTable_SizeChanged(object sender, EventArgs e)
        {
            var table = sender as ListView ?? listView1;
            if (table == listView1 && (_offlineVideoTestRunning || _offlineDualVideoMode || _preserveOfflineClosedLoopResult)) return;
            if (table.Columns.Count < 11) return;
            var width = Math.Max(120, table.ClientSize.Width - 360);
            if (table.Columns[10].Width != width) table.Columns[10].Width = width;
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
                _diagnosticLayoutOffline = offline;
                var widths = offline ? new[] {65,90,55,70,110,110,0,0,0,0,0} : new[] {88,0,0,0,0,0,68,68,68,68,180};
                for (var i = 0; i < widths.Length; i++) listView1.Columns[i].Width = widths[i];
                columnSopStepNo.Text = offline ? "序号" : "孔位";
                foreach (ListViewItem item in listView1.Items)
                    if (item.Tag is SopActionItem action)
                        item.SubItems[0].Text = offline ? ResolveAidtPhysicalSequence(action).ToString() : action.HoleId;
                panelHoleDiagnostics.Visible = !offline;
                DiagnosticTable_SizeChanged(listView1, EventArgs.Empty);
                listView1.RequestFullRowRedraw();
            }
            if (offline)
            {
                foreach (var row in listView1.Items.Cast<ListViewItem>().Where(row => row.Tag is UnboundDiagnosticTag).ToArray())
                    listView1.Items.Remove(row);
                listView1.RequestFullRowRedraw();
                return;
            }
            SynchronizeWorkpieceBRows();
            RefreshDiagnosticTable(listView1, "A", lblDiagnosticCycle);
            RefreshDiagnosticTable(listViewWorkpieceB, "B", lblDiagnosticCycleB);
        }

        /// <summary>只在SOP配置变化时增删B的孔位行，保留已有选择、滚动和本工件诊断。</summary>
        private void SynchronizeWorkpieceBRows()
        {
            var actions = listView1.Items.Cast<ListViewItem>().Where(item => item.Tag is SopActionItem)
                .Select(item => (SopActionItem)item.Tag).ToArray();
            var available = listViewWorkpieceB.Items.Cast<ListViewItem>().Where(item => item.Tag is SopActionItem).ToList();
            var desired = new List<ListViewItem>();
            foreach (var action in actions)
            {
                var row = available.FirstOrDefault(item => string.Equals(((SopActionItem)item.Tag).HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                if (row == null)
                {
                    row = new ListViewItem(action.HoleId);
                    EnsureDiagnosticCells(row);
                    row.SubItems[1].Text = action.HoleId;
                }
                else available.Remove(row);
                row.Tag = action;
                desired.Add(row);
            }
            var present = listViewWorkpieceB.Items.Cast<ListViewItem>().Where(item => item.Tag is SopActionItem).ToArray();
            if (present.SequenceEqual(desired)) return;
            var top = listViewWorkpieceB.Items.Count > 0 ? listViewWorkpieceB.TopItem : null;
            listViewWorkpieceB.BeginUpdate();
            try
            {
                foreach (var row in available) listViewWorkpieceB.Items.Remove(row);
                var offset = listViewWorkpieceB.Items.Count - desired.Count(row => row.ListView == listViewWorkpieceB);
                for (var index = 0; index < desired.Count; index++)
                {
                    var row = desired[index];
                    if (row.ListView == listViewWorkpieceB && row.Index == offset + index) continue;
                    if (row.ListView == listViewWorkpieceB) listViewWorkpieceB.Items.Remove(row);
                    listViewWorkpieceB.Items.Insert(offset + index, row);
                }
            }
            finally { listViewWorkpieceB.EndUpdate(); }
            if (top?.ListView == listViewWorkpieceB) listViewWorkpieceB.TopItem = top;
            listViewWorkpieceB.RequestFullRowRedraw();
        }

        /// <summary>从指定工件的周期生成独立诊断，批量更新后要求原生控件完整重绘行区域。</summary>
        private void RefreshDiagnosticTable(Common.Controls.BufferedListView table, string slot, Label statusLabel)
        {
            var currentItems = table.Items.Cast<ListViewItem>().ToArray();
            var actionRows = currentItems.Where(item => item.Tag is UnboundDiagnosticTag)
                .ToDictionary(item => ((UnboundDiagnosticTag)item.Tag).Key, item => item);
            var desiredActionKeys = new HashSet<string>(StringComparer.Ordinal);
            var additions = new List<(int Index, ListViewItem Item)>();
            var updates = new List<(ListViewItem Item, HoleDiagnosticRow Diagnostic)>();
            string cycleKey;
            string cycleText;
            lock (_sopSequenceSync)
            {
                _workpieceCycles.TryGetValue(slot, out var cycle);
                cycleKey = slot + ":" + cycle?.ArtifactSessionId;
                var machine = GetWorkpieceStateMachine(slot);
                var missing = new HashSet<string>(machine.GetMissingHoleIds(), StringComparer.OrdinalIgnoreCase);
                var tentative = new HashSet<string>(machine.GetTentativeHoleIds(), StringComparer.OrdinalIgnoreCase);
                cycleText = cycle == null ? "等待启动"
                    : (cycle.PlcModeEnabled ? "PLC联合" : "仅视觉") + (cycle.IsActive ? " · 检测中" : " · 已结束，结果保留");
                foreach (var item in currentItems)
                {
                    if (!(item.Tag is SopActionItem action)) continue;
                    var entry = BuildHoleDiagnosticEntry(action, slot, cycle, machine, missing, tentative, false);
                    if (DiagnosticCellsChanged(item, entry.Diagnostic)) updates.Add((item, entry.Diagnostic));
                }
                if (cycle != null)
                {
                    var index = 0;
                    foreach (var action in cycle.RivetingActions.Values.Where(action => string.IsNullOrWhiteSpace(action.HoleId)).OrderBy(action => action.ActionId))
                    {
                        var key = cycleKey + ":" + action.ActionId;
                        desiredActionKeys.Add(key);
                        var entry = BuildUnboundDiagnosticEntry(action, cycle, machine.RequireSequenceCheck, false);
                        if (!actionRows.TryGetValue(key, out var item))
                        {
                            item = new ListViewItem($"枪{action.GunNumber}未绑定") { Tag = new UnboundDiagnosticTag { Key = key }, UseItemStyleForSubItems = false };
                            item.SubItems.Add($"枪{action.GunNumber}未绑定");
                            ApplyDiagnosticCells(item, entry.Diagnostic);
                            additions.Add((index, item));
                        }
                        else if (DiagnosticCellsChanged(item, entry.Diagnostic)) updates.Add((item, entry.Diagnostic));
                        index++;
                    }
                }
            }
            var removals = actionRows.Where(pair => !desiredActionKeys.Contains(pair.Key)).Select(pair => pair.Value).ToArray();
            _displayedDiagnosticCycleKeys.TryGetValue(slot, out var displayedKey);
            var preserveView = string.Equals(displayedKey, cycleKey, StringComparison.Ordinal);
            _displayedDiagnosticCycleKeys[slot] = cycleKey;
            if (statusLabel.Text != cycleText) statusLabel.Text = cycleText;
            // 同内容轮询不向原生ListView发送写入或重绘请求，保留鼠标、选择与滚动位置。
            if (removals.Length == 0 && additions.Count == 0 && updates.Count == 0) return;
            var structureChanged = removals.Length > 0 || additions.Count > 0;
            var topItem = preserveView && structureChanged && table.Items.Count > 0 ? table.TopItem : null;
            if (structureChanged) table.BeginUpdate();
            try
            {
                foreach (var item in removals) table.Items.Remove(item);
                foreach (var entry in additions) table.Items.Insert(entry.Index, entry.Item);
                foreach (var update in updates) ApplyDiagnosticCells(update.Item, update.Diagnostic);
            }
            finally
            {
                if (structureChanged) table.EndUpdate();
            }
            // 新动作插到孔位之前或其他动作消失时，保持用户正在看的那一行，不强制追随最新动作。
            if (topItem != null && topItem.ListView == table && table.TopItem != topItem)
                table.TopItem = topItem;
            // 合并本轮内容变化后的重绘，避免结束批量更新/恢复滚动后留下旧的空白区域。
            table.RequestFullRowRedraw();
        }

        /// <summary>比较可见诊断与行提示，仅真实变化才更新原生控件；同时修复被旧状态路径改变的颜色。</summary>
        private static bool DiagnosticCellsChanged(ListViewItem item, HoleDiagnosticRow row)
        {
            if (item.SubItems.Count < 11 || item.UseItemStyleForSubItems) return true;
            var cells = new[] { row.Visual, row.Timing, row.Force, row.Sequence };
            for (var index = 0; index < cells.Length; index++)
                if (item.SubItems[index + 6].Text != cells[index].Text
                    || item.SubItems[index + 6].ForeColor != DiagnosticCellColor(cells[index].Tone)) return true;
            return item.SubItems[10].Text != row.Reason
                || item.SubItems[10].ForeColor != Color.FromArgb(225, 235, 242)
                || item.ToolTipText != item.SubItems[1].Text + "：" + (row.Details ?? row.Reason);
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
                    cycle.DiagnosticSequenceReasons.TryGetValue(action.HoleId, out var sequenceReason) ? sequenceReason : null);
            return entry;
        }

        /// <summary>生成独立未绑定动作行，保留枪号与动作号而不虚构所属孔位。</summary>
        private static HoleDiagnosticEntry BuildUnboundDiagnosticEntry(PlcRivetingActionResult action,
            WorkpieceCycleRuntimeState cycle, bool requireSequenceCheck, bool finalized)
        {
            var row = HoleDiagnosticBuilder.Build(cycle.PlcModeEnabled, !finalized && cycle.IsActive,
                false, false, false, false, requireSequenceCheck, action, true);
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
        private static void EnsureDiagnosticCells(ListViewItem item)
        {
            while (item.SubItems.Count < 11) item.SubItems.Add("—");
            if (item.UseItemStyleForSubItems) item.UseItemStyleForSubItems = false;
        }

        /// <summary>四项证据独立显示且可同时异常；完整原因通过行提示查看。</summary>
        private static void ApplyDiagnosticCells(ListViewItem item, HoleDiagnosticRow row)
        {
            EnsureDiagnosticCells(item);
            SetDiagnosticCell(item, 6, row.Visual);
            SetDiagnosticCell(item, 7, row.Timing);
            SetDiagnosticCell(item, 8, row.Force);
            SetDiagnosticCell(item, 9, row.Sequence);
            if (item.SubItems[10].Text != row.Reason) item.SubItems[10].Text = row.Reason;
            var reasonColor = Color.FromArgb(225, 235, 242);
            if (item.SubItems[10].ForeColor != reasonColor) item.SubItems[10].ForeColor = reasonColor;
            var tooltip = item.SubItems[1].Text + "：" + (row.Details ?? row.Reason);
            if (item.ToolTipText != tooltip) item.ToolTipText = tooltip;
        }

        /// <summary>颜色辅助文字诊断，绿色通过、黄色视觉、蓝色起止、粉红拉力、红色顺序。</summary>
        private static void SetDiagnosticCell(ListViewItem item, int index, HoleDiagnosticCell cell)
        {
            if (item.SubItems[index].Text != cell.Text) item.SubItems[index].Text = cell.Text;
            var color = DiagnosticCellColor(cell.Tone);
            if (item.SubItems[index].ForeColor != color) item.SubItems[index].ForeColor = color;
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
