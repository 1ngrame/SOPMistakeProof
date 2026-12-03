using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        /// <summary>仅在PLC模式校验地址、枪数及互斥孔位配置；无PLC模式使用独立视觉停留判定。</summary>
        private static string ValidatePlcRivetingConfiguration(ProjectParameters parameters, string slotId)
        {
            var variables = slotId == "A" ? parameters.PlcVariables : parameters.Plc2Variables;
            if (variables == null || !variables.Enabled)
                return string.Empty;
            var error = ProjectConfigurationNormalizer.ValidateGunAssignments(parameters, slotId);
            if (!string.IsNullOrEmpty(error)) return error;
            var workpiece = parameters.WorkpieceSlots.First(item => item != null && item.SlotId == slotId);
            var states = new[] { variables.GunStateAddress, variables.Gun2StateAddress, variables.Gun3StateAddress };
            var results = new[] { variables.GunRivetResultAddress, variables.Gun2RivetResultAddress, variables.Gun3RivetResultAddress };
            for (var index = 0; index < workpiece.GunCount; index++)
                if (string.IsNullOrWhiteSpace(states[index]) || (parameters.ProductionConfig.ForceResultValidationEnabled && string.IsNullOrWhiteSpace(results[index])))
                    return $"工件{slotId}枪{index + 1}的起止状态或拉力结果地址未配置。";
            if ((parameters.ProductionConfig.ForceResultValidationEnabled && results.Take(workpiece.GunCount).Select(value => value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != workpiece.GunCount)
                || states.Take(workpiece.GunCount).Select(value => value.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != workpiece.GunCount)
                return $"工件{slotId}各枪的起止状态地址和拉力结果地址必须分别独立。";
            return string.Empty;
        }

        /// <summary>按当前工位相机中真实配置的孔位建立枪号映射，保留原有通路顺序定义。</summary>
        private static Dictionary<string, int> CreateWorkpieceGunAssignments(ProjectParameters parameters, string slotId)
        {
            var cameras = parameters.Cameras.Where(camera => camera != null && camera.Enabled
                && string.Equals(camera.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase)).Select(camera => camera.CameraId).ToList();
            return parameters.SopActions.Where(action => action != null && action.Enabled && cameras.Any(cameraId =>
            {
                var observation = action.GetCameraObservation(cameraId, false);
                return observation != null && observation.Enabled && observation.Roi != null && observation.Roi.IsConfigured;
            })).ToDictionary(action => action.HoleId, action => action.GetGunNumber(slotId), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>冻结本工位近孔分组；全部PLC动作优先选择实际命中的预期孔，近孔模式只负责后备分配。</summary>
        private void ConfigurePlcNearHoleGroups(WorkpieceCycleRuntimeState cycle, ProjectParameters parameters, string slotId)
        {
            for (var gun = 1; gun <= cycle.GunCount; gun++)
                cycle.GunSignalStatistics[gun] = new PlcGunSignalStatistics
                {
                    GunNumber = gun,
                    ExpectedHoleCount = cycle.GunAssignments.Values.Count(assigned => assigned == gun)
                };
            if (parameters.ProductionConfig.NearHoleGroupModeEnabled)
            {
                var cameraIds = parameters.Cameras.Where(camera => camera != null && camera.Enabled
                    && string.Equals(camera.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                    .Select(camera => camera.CameraId).ToArray();
                cycle.NearHoleGroups = NearHoleGroupResolver.BuildPlcGroups(parameters.SopActions
                    .Where(action => action != null && cycle.GunAssignments.ContainsKey(action.HoleId)).ToArray(), slotId,
                    cameraIds, parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels);
            }
            cycle.RivetingGate = new PlcRivetingActionGate(slotId, cycle.GunAssignments,
                holeResolver: cycle.NearHoleGroups.Count == 0 ? null
                    : (gun, observed) => ResolvePlcNearHole(cycle, slotId, observed),
                expectedHoleProvider: gun => GetPlcRivetingExpectedHoles(cycle, slotId, gun),
                forceResultValidationEnabled: cycle.ForceResultValidationEnabled);
        }

        /// <summary>普通孔保留SOP预期；近孔组使用本组质量进度，顺序错误不使已合格组员重新占用动作。</summary>
        private IReadOnlyList<string> GetPlcRivetingExpectedHoles(WorkpieceCycleRuntimeState cycle, string slotId, int gun)
        {
            var completed = new HashSet<string>(GetPlcQualifiedHoleIds(cycle), StringComparer.OrdinalIgnoreCase);
            return GetWorkpieceStateMachine(slotId).CurrentSteps.Select(step =>
                    cycle.NearHoleGroups.TryGetValue(step.HoleId, out var group)
                        ? group.FirstOrDefault(hole => !completed.Contains(hole)) : step.HoleId)
                .Where(hole => hole != null && cycle.GunAssignments.TryGetValue(hole, out var assignedGun) && assignedGun == gun)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>只按本周期最新三项合格结果提供完成集合；不依赖SOP顺序游标，NG重试仍需取得OK。</summary>
        private static IReadOnlyList<string> GetPlcQualifiedHoleIds(WorkpieceCycleRuntimeState cycle)
        {
            return cycle.HoleRivetingResults.Where(pair => pair.Value.Status == PlcRivetingActionStatus.Ok)
                .Select(pair => pair.Key).ToArray();
        }

        /// <summary>候选全部属于同一近孔组时按本组首个未合格孔分配，组外遗漏独立交给顺序及整件判定。</summary>
        private string ResolvePlcNearHole(WorkpieceCycleRuntimeState cycle, string slotId, IReadOnlyList<string> observed)
        {
            var expected = GetWorkpieceStateMachine(slotId).CurrentSteps.Select(step => step.HoleId).ToArray();
            return NearHoleGroupResolver.ResolvePlcHole(observed, cycle.NearHoleGroups, expected, GetPlcQualifiedHoleIds(cycle));
        }

        /// <summary>按统一空间候选规则提交采集时刻与返回时刻，允许晚到帧补入旧动作且保留多枪歧义。</summary>
        private void ObservePlcRivetingFrame(string cameraId, string requestId, DateTime timestamp, IReadOnlyList<PointF> tips, string tipRejectionReason = null)
        {
            if (_offlineVideoTestRunning) return;
            var parameters = _runtimeContext?.CurrentProjectParameters;
            var camera = parameters == null ? null : ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
            if (camera == null) return;
            lock (_sopSequenceSync)
            {
                if (!_workpieceCycles.TryGetValue(camera.WorkpieceSlotId, out var cycle) || !cycle.IsActive || cycle.RivetingGate == null
                    || NormalizeUtcTimestamp(timestamp) < cycle.StartTimestamp) return;
                var assignments = cycle.GunAssignments ?? CreateWorkpieceGunAssignments(parameters, camera.WorkpieceSlotId);
                var localizationValid = _latestLiveHolePolygons.TryGetValue(cameraId, out var polygons) && polygons.Count > 0;
                var candidates = GunHoleCandidateResolver.Resolve(polygons, assignments, tips ?? Array.Empty<PointF>());
                cycle.RivetingGate.ObserveFrame(cameraId, requestId, NormalizeUtcTimestamp(timestamp), candidates.HoleIds,
                    DateTime.UtcNow, candidates.AmbiguousGunNumbers, tips?.Count ?? 0, localizationValid, tipRejectionReason);
                cycle.CycleLog?.Append(System.Threading.Interlocked.Increment(ref _displayLogSequence), DateTime.UtcNow,
                    $"视觉帧：{cameraId} request_id={requestId} 采集={NormalizeUtcTimestamp(timestamp):O} 定位有效={localizationValid} "
                    + $"枪嘴数={tips?.Count ?? 0} 原始孔位候选=[{string.Join("/", candidates.HoleIds)}] "
                    + $"跨枪歧义=[{string.Join("/", candidates.AmbiguousGunNumbers)}] 筛选原因={tipRejectionReason ?? "无"}。",
                    NormalizeUtcTimestamp(timestamp));
            }
        }

        /// <summary>定位失效立即撤销该相机的旧命中，防止下一次枪启动仍锁定过期孔位。</summary>
        private void ClearPlcRivetingCameraEvidence(string cameraId)
        {
            var parameters = _runtimeContext?.CurrentProjectParameters;
            var camera = parameters == null ? null : ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
            if (camera == null) return;
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(camera.WorkpieceSlotId, out var cycle))
                    cycle.RivetingGate?.ObserveFrame(cameraId, "clear-" + Guid.NewGuid().ToString("N"), DateTime.UtcNow,
                        Array.Empty<string>(), localizationValid: false, isInvalidation: true);
        }

        /// <summary>持续统计与判定所有枪；立即NG仅影响反馈，拉力开关采用本件开始时的快照。</summary>
        private void PollActivePlcRivetingGuns(PlcConnectionRuntime runtime)
        {
            lock (_sopSequenceSync)
            {
                if (!runtime.Connected || !_workpieceCycles.TryGetValue(runtime.WorkpieceSlotId, out var cycle)
                    || !cycle.IsActive || cycle.RivetingGate == null) return;
                var variables = runtime.Variables;
                var indices = new[] { variables.GunRivetIndexAddress, variables.Gun2RivetIndexAddress, variables.Gun3RivetIndexAddress };
                var states = new[] { variables.GunStateAddress, variables.Gun2StateAddress, variables.Gun3StateAddress };
                var results = new[] { variables.GunRivetResultAddress, variables.Gun2RivetResultAddress, variables.Gun3RivetResultAddress };
                // 同轮读到的边沿使用统一采样时刻；无法分辨的同时结束按既有动作先后结算，不让枪号读取顺序制造跳孔。
                var sampledAt = DateTime.UtcNow;
                for (var index = 0; index < cycle.GunCount; index++)
                {
                    var gun = index + 1;
                    if (!TryReadPlcValue(runtime, states[index], $"枪{gun}拉铆状态", "Bool",
                        address => runtime.Client.ReadBool(address), out bool finished))
                    {
                        RecordPlcGunSignalReadFailure(cycle, gun);
                        cycle.RivetingGate.InvalidateGun(gun, "拉铆状态读取失败，动作证据失效。");
                        continue;
                    }
                    ObservePlcGunSignalStatistics(cycle, runtime.WorkpieceSlotId, gun, finished, sampledAt);
                    ushort counter = 0;
                    var counterRead = !string.IsNullOrWhiteSpace(indices[index]) && TryReadPlcValue(runtime, indices[index],
                        $"枪{gun}铆钉序号", "UInt", address => runtime.Client.ReadUInt16(address), out counter);
                    // 工件结束后的补证据阶段只读取旧动作结果，不接受新的枪动作。
                    if (!cycle.RequestedPlcEndTimestamp.HasValue)
                        cycle.RivetingGate.ObserveState(gun, counter, finished, sampledAt);
                    else if (!finished)
                    {
                        // 已开始新的物理动作，旧动作不能再借用该枪寄存器；已缓存结果的视觉补帧仍保留。
                        cycle.RivetingGate.InvalidateAwaitingResult(gun, "工件结束补证据期间枪再次启动，旧动作未取得拉力结果，拒绝跨动作取结果。");
                        continue;
                    }
                    if (!finished || !cycle.RivetingGate.IsAwaitingResult(gun)) continue;
                    if (!TryReadPlcValue(runtime, results[index], $"枪{gun}拉力曲线结果", "UInt",
                        address => runtime.Client.ReadUInt16(address), out ushort quality)
                        || !TryReadPlcValue(runtime, states[index], $"枪{gun}拉铆状态复核", "Bool",
                        address => runtime.Client.ReadBool(address), out bool stillFinished))
                    {
                        cycle.RivetingGate.InvalidateGun(gun, "本次拉力结果或结束状态复核读取失败。");
                        continue;
                    }
                    // 计数只用于发现本次读结果期间跨过新动作，不比较启动计数与结束计数。
                    ushort verifiedCounter = counter;
                    var counterVerified = counterRead && TryReadPlcValue(runtime, indices[index], $"枪{gun}铆钉序号复核", "UInt",
                        address => runtime.Client.ReadUInt16(address), out verifiedCounter);
                    if (!stillFinished || (counterVerified && verifiedCounter != counter))
                    {
                        cycle.RivetingGate.InvalidateGun(gun, "读取结果期间状态或计数变化，拒绝跨动作取结果。");
                        continue;
                    }
                    cycle.RivetingGate.ObserveResult(gun, counter, quality, DateTime.UtcNow);
                }
                ConsumePlcRivetingUpdates(cycle, DateTime.UtcNow);
            }
        }

        /// <summary>仅在本周期采样边沿时打印累计次数；首次和重连样本明确标为基线，不冒充启动或停止。</summary>
        private void ObservePlcGunSignalStatistics(WorkpieceCycleRuntimeState cycle, string slotId, int gun, bool finished, DateTime timestamp)
        {
            if (!cycle.IsActive || cycle.GunSignalStatisticsFrozen || cycle.RequestedPlcEndTimestamp.HasValue
                || !cycle.GunSignalStatistics.TryGetValue(gun, out var statistics)) return;
            var baseline = !statistics.LastStateFinished.HasValue;
            if (statistics.Observe(finished, timestamp))
                AppendWorkpieceLog(slotId, $"枪信号统计：枪{gun}收到{(finished ? "停止" : "启动")}边沿；累计启动{statistics.StartCount}次、停止{statistics.StopCount}次（配置{statistics.ExpectedHoleCount}孔）。");
            else if (baseline)
                AppendWorkpieceLog(slotId, $"枪信号统计：枪{gun}建立状态基线{finished}，本次不计边沿{(finished ? "。" : "；首次观察已在作业中，启动是否发生无法确认。")}");
        }

        /// <summary>只在统计周期内记录状态读取空档；与动作是否已报警无关，结束后的补证据失败不追加。</summary>
        private static void RecordPlcGunSignalReadFailure(WorkpieceCycleRuntimeState cycle, int gun)
        {
            if (cycle.IsActive && !cycle.GunSignalStatisticsFrozen && !cycle.RequestedPlcEndTimestamp.HasValue
                && cycle.GunSignalStatistics.TryGetValue(gun, out var statistics)) statistics.RecordReadFailure();
        }

        /// <summary>正常结束或中断归档时打印一次各枪汇总，即使未配置录像目录也保留日志。</summary>
        private void LogPlcGunSignalStatistics(string slotId, WorkpieceCycleRuntimeState cycle)
        {
            if (!cycle.PlcModeEnabled || cycle.GunSignalStatisticsLogged) return;
            cycle.GunSignalStatisticsFrozen = true;
            cycle.GunSignalStatisticsLogged = true;
            foreach (var statistics in cycle.GunSignalStatistics.Values.OrderBy(item => item.GunNumber))
                AppendWorkpieceLog(slotId, "周期枪信号统计：" + statistics.Describe());
            AppendWorkpieceLog(slotId, "统计为软件实际采样到的边沿；差额为次数减配置孔数，负数不足、正数超出。次数相等不代表孔位合格，短脉冲或通信空档可能漏采。");
        }

        /// <summary>每轮先合并所有枪的最新证据，再按结束采样时间及动作先后结算，避免后到视觉造成假的顺序遗漏。</summary>
        private void ConsumePlcRivetingUpdates(WorkpieceCycleRuntimeState cycle, DateTime now)
        {
            bool acknowledged;
            do
            {
                acknowledged = false;
                foreach (var result in cycle.RivetingGate.DrainResults(now)) ApplyPlcRivetingResult(cycle, result);
                foreach (var action in cycle.RivetingActions.Values.Where(item => item.EndedAt != default)
                    .OrderBy(item => item.EndedAt).ThenBy(item => item.ActionId).ToArray())
                {
                    if (action.Status == PlcRivetingActionStatus.Invalid && string.IsNullOrEmpty(action.HoleId)) continue;
                    // 更早结束的动作还在等待证据时，保留后续动作，不把尚未返回误判为漏拉。
                    if (string.IsNullOrEmpty(action.HoleId) || action.Status == PlcRivetingActionStatus.WaitingForVisual) break;
                    if (cycle.SequenceCheckedActions.Add(action.ActionId))
                    {
                        var skipped = GetWorkpieceStateMachine(action.WorkpieceSlotId).GetSkippedHoleIds(action.HoleId);
                        if (skipped.Count > 0)
                        {
                            LatchPlcSequenceAlarm(cycle, action.WorkpieceSlotId, action.HoleId, skipped[0], action.EndedAt);
                        }
                    }
                    if (action.Status == PlcRivetingActionStatus.WaitingForResult) break;
                    if (action.Status != PlcRivetingActionStatus.Ok || !cycle.CompletedRivetingActions.Add(action.ActionId)) continue;
                    cycle.HasActionEvaluation = true;
                    var actionEvent = new RivetingActionEvent
                    {
                        HoleId = action.HoleId, GunNumber = action.GunNumber, ActionId = action.ActionId,
                        PlcRivetIndex = action.RivetIndex, PlcResultCode = action.ForceResultCode,
                        ForceResultValidationEnabled = cycle.ForceResultValidationEnabled,
                        StartTime = action.StartedAt, GunStartTime = action.StartedAt,
                        GunStopTime = action.EndedAt, EndTime = action.EndedAt, IsValid = true,
                        Message = $"枪{action.GunNumber}动作{action.ActionId}：视觉孔位、PLC起止已确认；" + (cycle.ForceResultValidationEnabled ? "本次拉力OK。" : "拉力判定未启用。")
                    };
                    var sequence = ProcessCompletedRivetingAction(action.WorkpieceSlotId, actionEvent);
                    acknowledged |= cycle.RivetingGate.AcknowledgeResult(action.ActionId);
                    if (_onlineTipSequenceStates.TryGetValue(action.WorkpieceSlotId, out var tipState)
                        && (sequence.ActionAccepted || sequence.IsOk)) tipState.CompletedHoleIds.Add(action.HoleId);
                    if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(() => ApplyPlcRivetingStatusToUi(cycle, action)));
                }
            } while (acknowledged);
        }

        /// <summary>整件结束早于最后视觉回执时保留原结束时间，待有限证据等待完成后再结算整件。</summary>
        private void CompleteDeferredPlcWorkpieceEnd(PlcConnectionRuntime runtime)
        {
            // 与新工件开始同在UI线程确认当前周期，防止排队的旧结束回调终止新工件。
            if (IsHandleCreated && InvokeRequired)
            {
                BeginInvoke(new Action(() => CompleteDeferredPlcWorkpieceEnd(runtime)));
                return;
            }
            DateTime? timestamp = null;
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(runtime.WorkpieceSlotId, out var cycle) && cycle.IsActive
                    && cycle.RequestedPlcEndTimestamp.HasValue
                    && !cycle.RivetingGate.GetPendingActions().Any(action => action.EndedAt != default))
                    timestamp = cycle.RequestedPlcEndTimestamp;
            if (timestamp.HasValue) RegisterPlcWorkpieceEndSignal(runtime.WorkpieceSlotId, timestamp.Value);
        }

        /// <summary>持续记录每个孔位的顺序错误；立即NG只锁存反馈，门控和后续孔位判定继续运行。</summary>
        private void LatchPlcSequenceAlarm(WorkpieceCycleRuntimeState cycle, string slotId, string actualHoleId, string expectedHoleId, DateTime timestamp)
        {
            cycle.HasSequenceError = true;
            var firstErrorForHole = cycle.SequenceErrorHoleIds.Add(actualHoleId);
            cycle.DiagnosticSequenceReasons[actualHoleId] = $"顺序错误：应先执行{expectedHoleId}，实际执行{actualHoleId}。";
            var skipped = GetWorkpieceStateMachine(slotId).GetSkippedHoleIds(actualHoleId);
            var qualified = new HashSet<string>(GetPlcQualifiedHoleIds(cycle), StringComparer.OrdinalIgnoreCase);
            var missing = skipped.Where(hole => !qualified.Contains(hole)).ToArray();
            var sequenceOnly = skipped.Where(qualified.Contains).ToArray();
            var missingText = missing.Length > 0 ? "漏拉孔位：" + string.Join("、", missing) + "（未取得已启用条件的合格证据）。" : string.Empty;
            if (sequenceOnly.Length > 0)
                missingText += "已有作业合格证据、顺序未确认：" + string.Join("、", sequenceOnly) + "。";
            if (!cycle.ImmediateMissingHoleNgEnabled)
            {
                if (firstErrorForHole)
                    AppendWorkpieceLog(slotId, $"顺序NG：应执行孔位{expectedHoleId}，实际已结束孔位{actualHoleId}。{missingText}继续检测后续孔位，等待工件结束信号后返回整件结果。");
                return;
            }
            LatchImmediatePlcNg(cycle, slotId, timestamp,
                $"顺序NG：应执行孔位{expectedHoleId}，实际已结束孔位{actualHoleId}。{missingText}");
        }

        /// <summary>仅首次NG锁存PLC反馈；保留活动周期，并让所有后续证据继续参与最终报告。</summary>
        private void LatchImmediatePlcNg(WorkpieceCycleRuntimeState cycle, string slotId, DateTime timestamp, string reason)
        {
            if (!cycle.ImmediateMissingHoleNgEnabled || cycle.SequenceAlarmResult != null) return;
            cycle.SequenceAlarmResult = new WorkpieceCycleResult
            {
                Accepted = true, WorkpieceSlotId = slotId, StartTimestamp = cycle.StartTimestamp,
                EndTimestamp = NormalizeUtcTimestamp(timestamp), Status = WorkpieceCycleStatus.Ng,
                PendingHoleId = string.Join(",", GetWorkpieceStateMachine(slotId).GetPendingHoleIds()),
                SequenceErrorHoleIds = string.Join(",", cycle.SequenceErrorHoleIds),
                Reason = reason + "立即反馈NG，继续判定后续孔位直到工件结束。"
            };
            AppendWorkpieceLog(slotId, cycle.SequenceAlarmResult.Reason);
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(() =>
                {
                    lock (_sopSequenceSync)
                        if (_workpieceCycles.TryGetValue(slotId, out var current) && ReferenceEquals(current, cycle) && cycle.IsActive && !cycle.SequenceAlarmSuperseded)
                            RefreshHoleDiagnostics();
                }));
        }

        /// <summary>在PLC轮询同轮写出锁存NG；不持业务锁做通信，写失败保留待发送状态以便重连重试。</summary>
        private void PublishPendingSequenceAlarm(PlcConnectionRuntime runtime)
        {
            WorkpieceCycleRuntimeState cycle;
            lock (_sopSequenceSync)
                if (!_workpieceCycles.TryGetValue(runtime.WorkpieceSlotId, out cycle)
                    || cycle.SequenceAlarmResult == null || cycle.SequenceAlarmPublished || cycle.SequenceAlarmSuperseded) return;
            if (!WritePlcCycleResult(cycle.SequenceAlarmResult)) return;
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(runtime.WorkpieceSlotId, out var current) && ReferenceEquals(current, cycle))
                    cycle.SequenceAlarmPublished = true;
        }

        /// <summary>通信失效时保留本次失败记录并清除边沿基线，重连后的首次True不能补成旧动作成功。</summary>
        private void InvalidatePlcRivetingGun(PlcConnectionRuntime runtime, WorkpieceCycleRuntimeState cycle, int gun, string reason)
        {
            RecordPlcGunSignalReadFailure(cycle, gun);
            cycle.RivetingGate?.InvalidateGun(gun, reason);
            if (cycle.RivetingGate != null) ConsumePlcRivetingUpdates(cycle, DateTime.UtcNow);
        }

        /// <summary>PLC断线或停止时撤销所有未结算枪动作；已确认的孔位质量记录仍保留。</summary>
        private void InvalidatePlcRivetingConnection(PlcConnectionRuntime runtime)
        {
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(runtime.WorkpieceSlotId, out var cycle) && cycle.IsActive)
                    for (var gun = 1; gun <= cycle.GunCount; gun++)
                        InvalidatePlcRivetingGun(runtime, cycle, gun, "PLC通信中断，本次动作需重新开始。");
        }

        /// <summary>按软件动作号保留异步状态；旧动作晚到可以结算，但不能覆盖同枪或同孔较新动作的显示与质量。</summary>
        private void ApplyPlcRivetingResult(WorkpieceCycleRuntimeState cycle, PlcRivetingActionResult result)
        {
            var wasBound = cycle.RivetingActions.TryGetValue(result.ActionId, out var previous) && !string.IsNullOrEmpty(previous.HoleId);
            cycle.RivetingActions[result.ActionId] = result;
            if (!wasBound && !string.IsNullOrEmpty(result.HoleId) && cycle.NearHoleGroups.TryGetValue(result.HoleId, out var group))
                AppendWorkpieceLog(result.WorkpieceSlotId, $"近孔组合分配：枪{result.GunNumber} 动作{result.ActionId}，原始命中[{result.ObservedHoleIds}]，孔组[{string.Join("/", group)}]，本次绑定{result.HoleId}。");
            if (!cycle.GunActions.TryGetValue(result.GunNumber, out var latestGun) || latestGun.ActionId <= result.ActionId)
                cycle.GunActions[result.GunNumber] = result;
            if (!string.IsNullOrWhiteSpace(result.HoleId))
            {
                if (!cycle.HoleRivetingResults.TryGetValue(result.HoleId, out var latestHole) || latestHole.ActionId <= result.ActionId)
                    cycle.HoleRivetingResults[result.HoleId] = result;
                if (result.Status == PlcRivetingActionStatus.Ng)
                    LatchImmediatePlcNg(cycle, result.WorkpieceSlotId, result.EndedAt,
                        $"孔位{result.HoleId}拉力NG：{result.Reason}");
            }
            // 未绑定动作只保留诊断；不能推进SOP，也不单独使整件异常。
            var ignoredUnboundAction = string.IsNullOrWhiteSpace(result.HoleId) && result.IsTerminal;
            var diagnosticUpdate = previous != null && previous.Status == result.Status
                && previous.HoleId == result.HoleId && previous.VisualDiagnosticDetail != result.VisualDiagnosticDetail;
            var statusText = diagnosticUpdate ? "诊断更新" : ignoredUnboundAction ? "未绑定动作已忽略（不参与整件判定）"
                : result.Status == PlcRivetingActionStatus.Started ? "拉铆开始"
                : result.Status == PlcRivetingActionStatus.WaitingForVisual ? "等待视觉补绑"
                : result.Status == PlcRivetingActionStatus.WaitingForResult ? "拉铆结束，等待拉力"
                : result.Status == PlcRivetingActionStatus.Ok ? (cycle.ForceResultValidationEnabled ? "拉力OK" : "作业完成（拉力判定未启用）")
                : result.Status == PlcRivetingActionStatus.Ng ? "拉力NG" : "拉铆证据异常";
            AppendWorkpieceLog(result.WorkpieceSlotId,
                $"枪{result.GunNumber} 动作{result.ActionId} PLC计数{result.RivetIndex}→{result.EndRivetIndex} 孔位{(string.IsNullOrEmpty(result.HoleId) ? "待绑定" : result.HoleId)}：{statusText} {result.Reason} {result.VisualDiagnosticDetail}");
            if (!string.IsNullOrEmpty(result.EvidenceRequestId))
                AppendWorkpieceDiagnosticLog(result.WorkpieceSlotId, $"动作{result.ActionId}视觉依据：{result.EvidenceCameraId} request_id={result.EvidenceRequestId} 采集={result.EvidenceCapturedAt:O}，孔位={result.HoleId}。");
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action(() => ApplyPlcRivetingStatusToUi(cycle, result)));
        }

        /// <summary>在原有A/B状态单元格显示拉铆中、待结果或质量失败，异步回调不得覆盖新周期或更新结果。</summary>
        private void ApplyPlcRivetingStatusToUi(WorkpieceCycleRuntimeState cycle, PlcRivetingActionResult result)
        {
            RefreshHoleDiagnostics();
            lock (_sopSequenceSync)
            {
                if (!_workpieceCycles.TryGetValue(result.WorkpieceSlotId, out var current) || !ReferenceEquals(current, cycle)
                    || !cycle.IsActive || string.IsNullOrEmpty(result.HoleId)
                    || !cycle.HoleRivetingResults.TryGetValue(result.HoleId, out var latest) || !ReferenceEquals(latest, result)) return;
                var item = FindSopSequenceItem(0, result.HoleId);
                var column = result.WorkpieceSlotId == "B" ? 5 : 4;
                if (item == null || item.Cells.Count <= column) return;
                if (result.Status == PlcRivetingActionStatus.Ok)
                {
                    // 三项合格即显示作业完成；顺序独立标注，不能因游标停在前孔而隐藏本孔合格证据。
                    var sequenceError = cycle.SequenceErrorHoleIds.Contains(result.HoleId);
                    var sequencePending = !cycle.SequenceCheckedActions.Contains(result.ActionId);
                    item.Cells[column].Value = sequenceError ? "已完成-顺序错误"
                        : sequencePending ? "已完成-待顺序确认" : "已完成";
                    ApplySopStatusTextColor(item, column, sequenceError || sequencePending ? Color.Gold : Color.LimeGreen);
                }
                else
                {
                    item.Cells[column].Value = result.Status == PlcRivetingActionStatus.Started ? $"枪{result.GunNumber}拉铆中"
                        : result.Status == PlcRivetingActionStatus.WaitingForVisual ? "待视觉确认"
                        : result.Status == PlcRivetingActionStatus.WaitingForResult ? "待拉力结果"
                        : result.Status == PlcRivetingActionStatus.Ng ? "拉力NG" : "拉铆证据异常";
                    ApplySopStatusTextColor(item, column, result.Status == PlcRivetingActionStatus.Started
                        || result.Status == PlcRivetingActionStatus.WaitingForResult || result.Status == PlcRivetingActionStatus.WaitingForVisual ? Color.Gold : Color.Red);
                }
            }
            RefreshAllSopHoleOverlays();
        }

        /// <summary>按本次PLC证据列出未合格孔位，区分未启动、未结束、等结果及拉力NG，不再误报停留不足。</summary>
        private static IReadOnlyList<string> BuildUnfinishedPlcRivetingLogs(string slotId, WorkpieceCycleRuntimeState cycle)
        {
            var messages = new List<string>();
            foreach (var hole in cycle.RequiredRivetingHoles)
            {
                if (!cycle.HoleRivetingResults.TryGetValue(hole, out var action))
                    messages.Add($"工件{slotId}孔位{hole}未完成：未取得已绑定孔位的PLC拉铆动作。");
                else if (action.Status != PlcRivetingActionStatus.Ok)
                {
                    var reason = action.Status == PlcRivetingActionStatus.Started ? "未收到本次拉铆结束信号。"
                        : action.Status == PlcRivetingActionStatus.WaitingForVisual ? "已收到结束信号，视觉孔位仍待确认。"
                        : action.Status == PlcRivetingActionStatus.WaitingForResult ? "已收到结束信号，尚未取得本次拉力结果。"
                        : action.Reason;
                    messages.Add($"工件{slotId}孔位{hole}未合格：枪{action.GunNumber}，{reason}");
                }
            }
            return messages;
        }

        /// <summary>仅按SOP顺序和必检孔最新拉铆质量结算；忽略未绑定动作，缺孔及已绑定异常仍不合格。</summary>
        private static void ApplyPlcRivetingCycleQuality(WorkpieceCycleRuntimeState cycle, WorkpieceCycleResult result)
        {
            if (cycle.SequenceAlarmResult != null)
            {
                result.Status = WorkpieceCycleStatus.Ng;
                result.Reason = "本件已触发立即NG；后续孔位已继续判定。" + result.Reason;
            }
            result.Reason = (result.Reason ?? string.Empty).Replace("未满足停留条件", "未完成拉铆联合判定或顺序确认")
                .Replace("只有提前停留、未按正确顺序再次停留", "已取得作业合格证据、但顺序未确认");
            var failed = cycle.RequiredRivetingHoles.Where(hole => !cycle.HoleRivetingResults.TryGetValue(hole, out var action)
                || action.Status != PlcRivetingActionStatus.Ok).ToArray();
            // 无法绑定孔位的误触发不参与整件判定；真实缺孔仍由RequiredRivetingHoles逐孔检查。
            if (failed.Length > 0)
            {
                if (result.Status == WorkpieceCycleStatus.Ok) result.Status = WorkpieceCycleStatus.Ng;
                result.PendingHoleId = string.Join(",", new[] { result.PendingHoleId }.Where(value => !string.IsNullOrWhiteSpace(value))
                    .SelectMany(value => value.Split(',')).Concat(failed).Distinct(StringComparer.OrdinalIgnoreCase));
                result.Reason += " 未取得本次已启用条件合格证据的孔位：" + string.Join("、", failed) + "。";
            }
        }
    }
}
