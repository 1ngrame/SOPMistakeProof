using System;
using System.Collections.Generic;
using System.Linq;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>按枪起止边沿建立动作，以采集时间补齐视觉证据并缓存拉力结果；调用方负责串行访问。</summary>
    public sealed class PlcRivetingActionGate
    {
        private readonly string _workpieceSlotId;
        private readonly Dictionary<string, int> _holeGunNumbers;
        private readonly TimeSpan _evidenceWindow;
        private readonly TimeSpan _resultTimeout;
        private readonly bool _forceResultValidationEnabled;
        private readonly TimeSpan _visualTimeout = TimeSpan.FromMilliseconds(800);
        private readonly Dictionary<string, List<CameraEvidence>> _cameras = new Dictionary<string, List<CameraEvidence>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, GunState> _guns = new Dictionary<int, GunState>();
        private readonly List<PendingAction> _pending = new List<PendingAction>();
        private readonly Queue<PlcRivetingActionResult> _results = new Queue<PlcRivetingActionResult>();
        private long _nextActionId;
        private readonly Func<int, IReadOnlyList<string>, string> _holeResolver;
        private readonly Func<int, IReadOnlyList<string>> _expectedHoleProvider;
        private readonly Dictionary<long, int> _unacknowledgedOkActions = new Dictionary<long, int>();

        /// <summary>复制孔位分配及周期拉力策略，默认接受启动前200毫秒至结束的图像，结束后等800毫秒视觉及使能时的5秒拉力结果。</summary>
        public PlcRivetingActionGate(string workpieceSlotId, IReadOnlyDictionary<string, int> holeGunNumbers,
            TimeSpan? evidenceWindow = null, TimeSpan? resultTimeout = null,
            Func<int, IReadOnlyList<string>, string> holeResolver = null,
            Func<int, IReadOnlyList<string>> expectedHoleProvider = null, bool forceResultValidationEnabled = true)
        {
            if (string.IsNullOrWhiteSpace(workpieceSlotId)) throw new ArgumentException("工位不能为空。", nameof(workpieceSlotId));
            if (holeGunNumbers == null) throw new ArgumentNullException(nameof(holeGunNumbers));
            _workpieceSlotId = workpieceSlotId;
            _holeResolver = holeResolver;
            _expectedHoleProvider = expectedHoleProvider;
            _forceResultValidationEnabled = forceResultValidationEnabled;
            _evidenceWindow = evidenceWindow ?? TimeSpan.FromMilliseconds(200);
            _resultTimeout = resultTimeout ?? TimeSpan.FromSeconds(5);
            if (_evidenceWindow <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(evidenceWindow));
            if (_resultTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(resultTimeout));
            _holeGunNumbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in holeGunNumbers)
            {
                if (string.IsNullOrWhiteSpace(pair.Key)) throw new ArgumentException("孔位编号不能为空。", nameof(holeGunNumbers));
                ValidateGunNumber(pair.Value);
                _holeGunNumbers.Add(pair.Key, pair.Value);
            }
        }

        /// <summary>保留两秒采集帧并接受逆序返回；同请求去重，空帧和跨枪歧义参与相机最新证据判定。</summary>
        public void ObserveFrame(string cameraId, string requestId, DateTime capturedAt, IReadOnlyList<string> holeIds,
            DateTime? receivedAt = null, IReadOnlyList<int> ambiguousGunNumbers = null,
            int? detectedTipCount = null, bool localizationValid = true, string tipRejectionReason = null, bool isInvalidation = false)
        {
            if (string.IsNullOrWhiteSpace(cameraId) || string.IsNullOrWhiteSpace(requestId)) return;
            var now = receivedAt ?? DateTime.UtcNow;
            ExpireActions(now);
            PruneFrames(now);
            if (capturedAt < now.AddSeconds(-2) || capturedAt > now) return;
            if (!_cameras.TryGetValue(cameraId, out var frames))
            {
                frames = new List<CameraEvidence>();
                _cameras.Add(cameraId, frames);
            }
            if (frames.Any(frame => string.Equals(frame.RequestId, requestId, StringComparison.Ordinal))) return;
            var arrivedEvidence = new CameraEvidence
            {
                CameraId = cameraId, RequestId = requestId, CapturedAt = capturedAt,
                HoleIds = new HashSet<string>(holeIds ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase),
                AmbiguousGunNumbers = new HashSet<int>(ambiguousGunNumbers ?? Array.Empty<int>()),
                DetectedTipCount = detectedTipCount, LocalizationValid = localizationValid,
                TipRejectionReason = tipRejectionReason, IsInvalidation = isInvalidation
            };
            frames.Add(arrivedEvidence);
            foreach (var action in _pending.OrderBy(item => item.StartedAt).ThenBy(item => item.ActionId).ToArray())
            {
                if (!string.IsNullOrEmpty(action.HoleId) && _expectedHoleProvider == null) continue;
                var previousDiagnostic = action.VisualDiagnosticDetail;
                if (!TryBindHole(action, arrivedEvidence, now))
                {
                    if (previousDiagnostic != action.VisualDiagnosticDetail)
                        Emit(action, action.Status, action.Reason);
                    continue;
                }
                Emit(action, action.EndedAt == default ? PlcRivetingActionStatus.Started : PlcRivetingActionStatus.WaitingForResult, string.Empty);
                TryComplete(action);
            }
        }

        /// <summary>首次读数只建基线；下降沿生成软件动作号，上升沿记录结束序号而不要求与启动序号相等。</summary>
        public PlcRivetingActionResult ObserveState(int gunNumber, ushort rivetIndex, bool isFinished, DateTime timestamp)
        {
            ValidateGunNumber(gunNumber);
            ExpireActions(timestamp);
            PruneFrames(timestamp);
            if (!_guns.TryGetValue(gunNumber, out var state))
            {
                _guns.Add(gunNumber, new GunState { IsFinished = isFinished, LastObservedAt = timestamp });
                return null;
            }
            if (timestamp < state.LastObservedAt) return null;
            state.LastObservedAt = timestamp;
            if (state.IsFinished == isFinished) return null;
            state.IsFinished = isFinished;
            if (!isFinished)
            {
                // 已结束且拉力已满足或未启用的旧动作继续等待图像；使能时未缓存结果不能借用新一次寄存器。
                if (state.Action != null && (state.Action.EndedAt == default
                    || (_forceResultValidationEnabled && state.Action.ForceResultCode == 0)))
                    FinishInvalid(state.Action, "下一次拉铆已开始，上一动作未取得完整结束及拉力结果。", PlcRivetingFailureKind.InterruptedByNextAction);
                var action = new PendingAction
                {
                    ActionId = ++_nextActionId, GunNumber = gunNumber, RivetIndex = rivetIndex,
                    StartedAt = timestamp, CaptureLowerBound = timestamp - _evidenceWindow
                };
                if (state.LastEndedAt != default && action.CaptureLowerBound <= state.LastEndedAt)
                    action.CaptureLowerBound = state.LastEndedAt.AddTicks(1);
                foreach (var other in _pending.Where(other => other.GunNumber != gunNumber && other.EndedAt == default))
                {
                    other.ConcurrentGunActivity = true;
                    action.ConcurrentGunActivity = true;
                    if (string.IsNullOrEmpty(other.HoleId) && other.OtherGunHoles.Count > 0)
                    {
                        DescribeVisualDiagnostics(other);
                        Emit(other, other.Status, other.Reason);
                    }
                }
                state.Action = action;
                _pending.Add(action);
                TryBindHole(action, now: timestamp);
                return Emit(action, PlcRivetingActionStatus.Started,
                    string.IsNullOrEmpty(action.HoleId) ? "等待本次拉铆区间内采集的枪嘴孔位证据。" : string.Empty);
            }
            state.LastEndedAt = timestamp;
            if (state.Action == null) return null;
            var endedAction = state.Action;
            endedAction.EndedAt = timestamp;
            endedAction.EndRivetIndex = rivetIndex;
            if (_expectedHoleProvider != null) TryBindHole(endedAction, now: timestamp);
            if (!_forceResultValidationEnabled)
            {
                var completed = TryComplete(endedAction);
                if (completed != null) return completed;
            }
            return Emit(endedAction, string.IsNullOrEmpty(endedAction.HoleId)
                ? PlcRivetingActionStatus.WaitingForVisual : PlcRivetingActionStatus.WaitingForResult,
                string.IsNullOrEmpty(endedAction.HoleId) ? "已结束，等待视觉孔位确认。" : string.Empty);
        }

        /// <summary>只读取当前枪已结束且尚未缓存结果的动作，旧动作等待视觉时不再读取PLC结果。</summary>
        public bool IsAwaitingResult(int gunNumber)
        {
            return _forceResultValidationEnabled && _guns.TryGetValue(gunNumber, out var state) && state.Action != null
                && state.Action.EndedAt != default && state.Action.ForceResultCode == 0;
        }

        /// <summary>工件结束后的新枪动作使旧寄存器失去归属时，仅撤销该枪尚未取得拉力的已结束动作，保留已缓存结果的视觉补证据。</summary>
        public void InvalidateAwaitingResult(int gunNumber, string reason)
        {
            ValidateGunNumber(gunNumber);
            if (IsAwaitingResult(gunNumber))
                FinishInvalid(_guns[gunNumber].Action, reason, PlcRivetingFailureKind.InterruptedByNextAction);
        }

        /// <summary>在当前结束动作内缓存OK/NG；序号仅供诊断，视觉迟到时保留结果直到补绑或超时。</summary>
        public PlcRivetingActionResult ObserveResult(int gunNumber, ushort rivetIndex, ushort resultCode, DateTime timestamp)
        {
            ValidateGunNumber(gunNumber);
            ExpireActions(timestamp);
            if (!_guns.TryGetValue(gunNumber, out var state) || !IsAwaitingResult(gunNumber)) return null;
            var action = state.Action;
            if (timestamp < action.EndedAt || resultCode == 0) return null;
            action.ForceResultCode = resultCode; // 保存非法原始值供诊断，不能把它误显示为结果缺失。
            if (resultCode != 1 && resultCode != 2)
                return FinishInvalid(action, "拉力结果编码无效：" + resultCode + "。", PlcRivetingFailureKind.InvalidForceCode);
            if (string.IsNullOrEmpty(action.HoleId))
                return Emit(action, PlcRivetingActionStatus.WaitingForVisual, "已缓存本次拉力结果，等待视觉孔位确认。");
            return TryComplete(action);
        }

        /// <summary>推进补绑和结果超时并一次性取出变化快照；稳定轮询不会重复输出旧事件。</summary>
        public IReadOnlyList<PlcRivetingActionResult> DrainResults(DateTime now)
        {
            ExpireActions(now);
            PruneFrames(now);
            // 近孔动作可能等待前一动作提交SOP；每轮在当前期望值下重试原始视觉证据。
            if (_holeResolver != null || _expectedHoleProvider != null)
                foreach (var action in _pending.OrderBy(item => item.ActionId).ToArray())
                    if (string.IsNullOrEmpty(action.HoleId) && TryBindHole(action, now: now))
                    {
                        Emit(action, action.EndedAt == default ? PlcRivetingActionStatus.Started : PlcRivetingActionStatus.WaitingForResult, string.Empty);
                        TryComplete(action);
                    }
            var results = _results.ToArray();
            _results.Clear();
            return results;
        }

        /// <summary>调用方提交SOP结果后解除同枪近孔分配屏障，后续动作才能读取更新后的期望孔位。</summary>
        public bool AcknowledgeResult(long actionId)
        {
            return _unacknowledgedOkActions.Remove(actionId);
        }

        /// <summary>返回尚未结算的独立动作快照，供外部按实际结束时间协调多枪顺序。</summary>
        public IReadOnlyList<PlcRivetingActionResult> GetPendingActions()
        {
            return _pending.OrderBy(action => action.ActionId)
                .Select(action => CreateResult(action, action.Status, action.Reason)).ToArray();
        }

        /// <summary>读失败或断线使该枪所有未结算动作失效并清除基线，重连首帧不产生伪开始。</summary>
        public void InvalidateGun(int gunNumber, string reason = "PLC读取失败或断线，本次动作证据失效。")
        {
            foreach (var action in _pending.Where(item => item.GunNumber == gunNumber).ToArray())
                FinishInvalid(action, reason);
            _guns.Remove(gunNumber);
        }

        /// <summary>周期切换清除动作、队列和图像，保留动作编号单调递增以避免旧回调串用。</summary>
        public void Clear()
        {
            _guns.Clear();
            _unacknowledgedOkActions.Clear();
            _cameras.Clear();
            _pending.Clear();
            _results.Clear();
        }

        /// <summary>接收本次区间内新返回的帧，启动前补偿只取相机最新证据；跨孔/跨枪歧义不猜测，确认后锁定。</summary>
        private bool TryBindHole(PendingAction action, CameraEvidence arrivedEvidence = null, DateTime? now = null)
        {
            if (_expectedHoleProvider != null)
                return TryBindExpectedHole(action, arrivedEvidence, now ?? DateTime.UtcNow);
            // 进行中的动作持续接收采集帧；结束后仅允许补入结束时刻及之前采集的图像。
            var upperBound = action.EndedAt == default ? DateTime.MaxValue : action.EndedAt;
            // 已到达但等待SOP结算的证据属于本次动作，不随全局两秒帧缓存被裁剪。
            var deferredFrames = arrivedEvidence == null ? action.DeferredFrames : null;
            if (deferredFrames != null) action.DeferredFrames = null;
            var latestFrames = deferredFrames != null
                ? deferredFrames.Where(frame => frame.CapturedAt >= action.CaptureLowerBound && frame.CapturedAt <= upperBound).ToArray()
                : _cameras.Values.Select(frames =>
            {
                // 运行中采集的真实命中不能被先返回的更新空帧抹掉；启动前旧帧仍遵守最新证据规则。
                if (arrivedEvidence != null && arrivedEvidence.CapturedAt >= action.StartedAt
                    && arrivedEvidence.CapturedAt >= action.CaptureLowerBound
                    && arrivedEvidence.CapturedAt <= upperBound && frames.Contains(arrivedEvidence))
                    return arrivedEvidence;
                return frames.Where(frame => frame.CapturedAt >= action.CaptureLowerBound && frame.CapturedAt <= upperBound)
                    .OrderByDescending(frame => frame.CapturedAt).FirstOrDefault();
            }).Where(frame => frame != null).ToArray();
            foreach (var frame in latestFrames) AccumulateVisualDiagnostics(action, frame);
            var previousIssue = action.VisualIssue;
            var previousDetail = action.VisualDiagnosticDetail;
            DescribeVisualDiagnostics(action);
            if (action.SawOwnCandidate && (previousIssue == PlcVisualIssue.MultipleHoles
                || previousIssue == PlcVisualIssue.CrossGunAmbiguity || previousIssue == PlcVisualIssue.NearHoleConflict
                || previousIssue == PlcVisualIssue.PreviousActionPending))
            {
                action.VisualIssue = previousIssue;
                action.VisualDiagnosticDetail = previousDetail;
            }
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedFrames = new List<CameraEvidence>();
            foreach (var frame in latestFrames)
            {
                if (frame.ClaimedActions.TryGetValue(action.GunNumber, out var claimedBy) && claimedBy != action.ActionId) continue;
                if (frame.AmbiguousGunNumbers.Contains(action.GunNumber))
                {
                    action.VisualIssue = PlcVisualIssue.CrossGunAmbiguity;
                    action.VisualDiagnosticDetail = "跨枪ROI重叠：同一枪嘴落入不同枪的孔域，无法唯一归属。";
                    action.VisualError = action.VisualDiagnosticDetail;
                    return false;
                }
                bool relevant = false;
                foreach (var hole in frame.HoleIds)
                {
                    if (hole == null || !_holeGunNumbers.TryGetValue(hole, out var gun) || gun != action.GunNumber) continue;
                    candidates.Add(hole);
                    relevant = true;
                }
                if (relevant) usedFrames.Add(frame);
            }
            var observedHoles = candidates.OrderBy(hole => hole, StringComparer.OrdinalIgnoreCase).ToArray();
            if (_holeResolver != null && candidates.Count > 0)
            {
                // 同枪上一动作尚未结算时不预占期望孔；保留本次原始命中，待SOP更新后分配。
                if (_pending.Any(previous => previous.GunNumber == action.GunNumber && previous.ActionId < action.ActionId)
                    || _unacknowledgedOkActions.Any(previous => previous.Value == action.GunNumber && previous.Key < action.ActionId))
                {
                    if (!string.IsNullOrEmpty(_holeResolver(action.GunNumber, observedHoles)))
                        action.DeferredFrames = usedFrames.ToArray();
                    action.VisualIssue = PlcVisualIssue.PreviousActionPending;
                    action.VisualDiagnosticDetail = "前次动作未结算：本次近孔候选[" + string.Join("/", observedHoles) + "]等待同枪顺序结算。";
                    action.VisualError = action.VisualDiagnosticDetail;
                    return false;
                }
                var assignedHole = _holeResolver(action.GunNumber, observedHoles);
                if (!string.IsNullOrEmpty(assignedHole) && _holeGunNumbers.TryGetValue(assignedHole, out var assignedGun)
                    && assignedGun == action.GunNumber)
                    candidates = new HashSet<string>(new[] { assignedHole }, StringComparer.OrdinalIgnoreCase);
                else
                {
                    action.VisualIssue = PlcVisualIssue.NearHoleConflict;
                    action.VisualDiagnosticDetail = "近孔分配冲突：候选[" + string.Join("/", observedHoles) + "]不符合当前顺序或不属于同一孔组。";
                    action.VisualError = action.VisualDiagnosticDetail;
                    return false;
                }
            }
            if (candidates.Count != 1)
            {
                if (candidates.Count > 1)
                {
                    action.VisualIssue = PlcVisualIssue.MultipleHoles;
                    action.VisualDiagnosticDetail = "多孔候选冲突：枪" + action.GunNumber + "同时候选[" + string.Join("/", candidates.OrderBy(hole => hole)) + "]，无法唯一绑定。";
                }
                action.VisualError = action.VisualDiagnosticDetail;
                return false;
            }
            action.VisualIssue = PlcVisualIssue.None;
            action.VisualDiagnosticDetail = string.Empty;
            action.HoleId = candidates.Single();
            action.ObservedHoleIds = string.Join("/", observedHoles);
            action.DeferredFrames = null;
            var evidence = usedFrames.OrderBy(frame => Math.Abs((frame.CapturedAt - action.StartedAt).Ticks)).First();
            action.EvidenceCapturedAt = evidence.CapturedAt;
            action.EvidenceCameraId = evidence.CameraId;
            action.EvidenceRequestId = evidence.RequestId;
            foreach (var frame in usedFrames) frame.ClaimedActions[action.GunNumber] = action.ActionId;
            return true;
        }

        /// <summary>累计本动作有效命中；任意一次命中预期孔即优先绑定，不要求停留，非预期候选等结束补帧窗口后再分配。</summary>
        private bool TryBindExpectedHole(PendingAction action, CameraEvidence arrivedEvidence, DateTime now)
        {
            var upperBound = action.EndedAt == default ? now : action.EndedAt;
            // 启动前仍只取每相机最新补偿帧；动作内所有已返回帧参与累计，空帧不撤销先前命中。
            var frames = arrivedEvidence != null ? new[] { arrivedEvidence }
                : _cameras.Values.SelectMany(items => items.Where(frame => frame.CapturedAt >= action.StartedAt)
                    .Concat(items.Where(frame => frame.CapturedAt < action.StartedAt)
                        .OrderByDescending(frame => frame.CapturedAt).Take(1))).ToArray();
            foreach (var frame in frames)
            {
                if (frame.CapturedAt < action.CaptureLowerBound || frame.CapturedAt > upperBound) continue;
                AccumulateVisualDiagnostics(action, frame);
                if (frame.CapturedAt < action.StartedAt
                    && (!action.LatestPreStartFrames.TryGetValue(frame.CameraId, out var latest) || latest.CapturedAt < frame.CapturedAt))
                    action.LatestPreStartFrames[frame.CameraId] = frame;
            }
            // 结束采样时间可能早于其处理回调；确认后裁掉区间外候选，并撤销被较新补偿空帧取代的旧命中。
            foreach (var pair in action.CandidateEvidence.ToArray())
                if (pair.Value.CapturedAt > upperBound || (pair.Value.CapturedAt < action.StartedAt
                    && action.LatestPreStartFrames.TryGetValue(pair.Value.CameraId, out var latest)
                    && !ReferenceEquals(pair.Value, latest)))
                    action.CandidateEvidence.Remove(pair.Key);
            foreach (var frame in frames)
            {
                if (frame.CapturedAt < action.CaptureLowerBound || frame.CapturedAt > upperBound) continue;
                if (frame.CapturedAt < action.StartedAt && action.LatestPreStartFrames.TryGetValue(frame.CameraId, out var latest)
                    && !ReferenceEquals(frame, latest)) continue;
                if (frame.IsInvalidation || !frame.LocalizationValid
                    || frame.AmbiguousGunNumbers.Contains(action.GunNumber)
                    || (frame.ClaimedActions.TryGetValue(action.GunNumber, out var owner) && owner != action.ActionId)) continue;
                foreach (var hole in frame.HoleIds)
                    if (hole != null && _holeGunNumbers.TryGetValue(hole, out var gun) && gun == action.GunNumber
                        && (!action.CandidateEvidence.TryGetValue(hole, out var previous)
                            || (previous.CapturedAt < action.StartedAt && frame.CapturedAt >= action.StartedAt)))
                        action.CandidateEvidence[hole] = frame;
            }
            var observed = action.CandidateEvidence.Where(pair =>
                !pair.Value.ClaimedActions.TryGetValue(action.GunNumber, out var owner) || owner == action.ActionId)
                .Select(pair => pair.Key).OrderBy(hole => hole, StringComparer.OrdinalIgnoreCase).ToArray();
            var previousObserved = action.ObservedHoleIds;
            action.ObservedHoleIds = string.Join("/", observed);
            if (!string.IsNullOrEmpty(action.HoleId))
                return previousObserved != action.ObservedHoleIds;
            DescribeVisualDiagnostics(action);
            if (HasPreviousUnsettledAction(action))
            {
                action.VisualIssue = PlcVisualIssue.PreviousActionPending;
                action.VisualDiagnosticDetail = "前次动作未结算：本次累计候选[" + action.ObservedHoleIds + "]等待同枪顺序结算。";
                action.VisualError = action.VisualDiagnosticDetail;
                return false;
            }
            if (action.ExpectedHoleIds == null)
                action.ExpectedHoleIds = (_expectedHoleProvider(action.GunNumber) ?? Array.Empty<string>())
                    .Where(hole => hole != null && _holeGunNumbers.TryGetValue(hole, out var gun) && gun == action.GunNumber)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var expectedHits = observed.Intersect(action.ExpectedHoleIds, StringComparer.OrdinalIgnoreCase).ToArray();
            string selected = expectedHits.Length == 1 ? expectedHits[0] : null;
            if (selected != null && (action.EndedAt == default
                || (action.ExpectedHoleIds.Length > 1 && now - action.EndedAt < _visualTimeout)))
            {
                action.VisualIssue = PlcVisualIssue.Unresolved;
                action.VisualDiagnosticDetail = "已命中预期孔[" + selected + "]，等待结束及必要的补帧确认。";
                action.VisualError = action.VisualDiagnosticDetail;
                return false;
            }
            if (expectedHits.Length > 1)
            {
                action.VisualIssue = PlcVisualIssue.MultipleHoles;
                action.VisualDiagnosticDetail = "多孔候选冲突：本动作命中多个预期孔[" + string.Join("/", expectedHits) + "]，无法唯一绑定。";
            }
            else if (selected == null && observed.Length > 0)
            {
                // 先命中其它孔不能抢占动作；留出整个作业区间及结束后的迟到帧等待，供预期孔优先匹配。
                if (action.EndedAt == default || now - action.EndedAt < _visualTimeout)
                {
                    action.VisualIssue = PlcVisualIssue.Unresolved;
                    action.VisualDiagnosticDetail = "已累计候选[" + action.ObservedHoleIds + "]，等待本动作预期孔命中或结束补帧完成。";
                }
                else
                {
                    selected = _holeResolver != null ? _holeResolver(action.GunNumber, observed)
                        : observed.Length == 1 ? observed[0] : null;
                    if (string.IsNullOrWhiteSpace(selected))
                    {
                        action.VisualIssue = _holeResolver != null ? PlcVisualIssue.NearHoleConflict : PlcVisualIssue.MultipleHoles;
                        action.VisualDiagnosticDetail = "累计候选[" + action.ObservedHoleIds + "]，本动作预期["
                            + string.Join("/", action.ExpectedHoleIds) + "]；"
                            + (_holeResolver != null ? "未命中唯一预期孔，且无法按同一近孔组的未完成进度分配。"
                                : "未命中唯一预期孔，多孔候选无法唯一分配。");
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(selected) || !_holeGunNumbers.TryGetValue(selected, out var selectedGun) || selectedGun != action.GunNumber)
            {
                action.VisualError = action.VisualDiagnosticDetail;
                return false;
            }
            // 精确命中必须引用所选孔自己的帧；只有既有近孔映射才允许引用同组其它孔的原始证据。
            var evidence = action.CandidateEvidence.TryGetValue(selected, out var exactEvidence) ? exactEvidence
                : action.CandidateEvidence[observed[0]];
            action.HoleId = selected;
            action.VisualIssue = PlcVisualIssue.None;
            action.VisualDiagnosticDetail = string.Empty;
            action.VisualError = string.Empty;
            action.EvidenceCapturedAt = evidence.CapturedAt;
            action.EvidenceCameraId = evidence.CameraId;
            action.EvidenceRequestId = evidence.RequestId;
            evidence.ClaimedActions[action.GunNumber] = action.ActionId;
            return true;
        }

        /// <summary>同枪前动作的质量及SOP结果提交后才冻结后动作预期；不同枪之间不互相占用候选。</summary>
        private bool HasPreviousUnsettledAction(PendingAction action)
        {
            return _pending.Any(previous => previous.GunNumber == action.GunNumber && previous.ActionId < action.ActionId)
                || _unacknowledgedOkActions.Any(previous => previous.Value == action.GunNumber && previous.Key < action.ActionId);
        }

        /// <summary>只保留本次真实起止区间内的诊断事实；不把启动前补偿帧作为用错枪依据。</summary>
        private void AccumulateVisualDiagnostics(PendingAction action, CameraEvidence frame)
        {
            if (frame.CapturedAt < action.StartedAt || (action.EndedAt != default && frame.CapturedAt > action.EndedAt)) return;
            if (frame.IsInvalidation) { action.SawInvalidLocalization = true; return; }
            action.SawFrame = true;
            action.DiagnosticCameraId = frame.CameraId;
            action.DiagnosticRequestId = frame.RequestId;
            action.DiagnosticCapturedAt = frame.CapturedAt;
            if (!string.IsNullOrWhiteSpace(frame.TipRejectionReason)) action.TipRejectionReasons.Add(frame.TipRejectionReason);
            if (!frame.LocalizationValid) { action.SawInvalidLocalization = true; return; }
            action.SawLocalizedFrame = true;
            if (!frame.DetectedTipCount.HasValue) action.UnknownTipCount = true;
            if (frame.DetectedTipCount > 0 || frame.HoleIds.Count > 0) action.SawTip = true;
            foreach (var hole in frame.HoleIds)
                if (_holeGunNumbers.TryGetValue(hole, out var gun))
                {
                    if (gun == action.GunNumber) action.SawOwnCandidate = true;
                    else action.OtherGunHoles.Add(hole + "[枪" + gun + "]");
                }
        }

        /// <summary>从整段已收到的证据解释未绑定原因；枪身份无法由ROI证明，用枪判断始终保留疑似边界。</summary>
        private static void DescribeVisualDiagnostics(PendingAction action)
        {
            if (action.SawOwnCandidate)
            {
                action.VisualIssue = PlcVisualIssue.Unresolved;
                action.VisualDiagnosticDetail = "本枪候选未完成绑定：已有视觉候选，但未形成唯一有效动作关联。";
            }
            else if (action.OtherGunHoles.Count > 0)
            {
                action.VisualIssue = action.ConcurrentGunActivity ? PlcVisualIssue.ConcurrentGuns : PlcVisualIssue.GunHoleMismatch;
                action.VisualDiagnosticDetail = (action.ConcurrentGunActivity ? "多枪关联不明" : "枪孔不匹配（疑似用错枪）")
                    + "：PLC枪" + action.GunNumber + "期间仅见其他枪孔域 " + string.Join("/", action.OtherGunHoles.OrderBy(hole => hole))
                    + (action.ConcurrentGunActivity ? "；多枪同时动作，无法确认物理枪归属。" : "；核对用枪、孔位配置及PLC枪号映射，不能据此确诊拿反。");
            }
            else if (!action.SawFrame)
            {
                action.VisualIssue = PlcVisualIssue.NoFrame;
                action.VisualDiagnosticDetail = "未收到有效视觉结果：本次起止区间内无可用采集结果，不能认定模型漏检。";
            }
            else if (!action.SawLocalizedFrame)
            {
                action.VisualIssue = PlcVisualIssue.LocalizationInvalid;
                action.VisualDiagnosticDetail = "定位无效：孔位映射不可用，无法判断枪嘴命中哪个孔。";
            }
            else if (!action.SawTip && action.TipRejectionReasons.Count > 0)
            {
                action.VisualIssue = PlcVisualIssue.TipRejected;
                action.VisualDiagnosticDetail = string.Join("；", action.TipRejectionReasons.OrderBy(reason => reason));
            }
            else if (!action.SawTip && !action.UnknownTipCount)
            {
                action.VisualIssue = PlcVisualIssue.NoTip;
                action.VisualDiagnosticDetail = "未检出枪嘴：已收到有效定位帧，但本次区间内没有枪嘴检出；需核对遮挡、视野或识别。";
            }
            else
            {
                action.VisualIssue = action.SawTip ? PlcVisualIssue.OutsideHole : PlcVisualIssue.Unresolved;
                action.VisualDiagnosticDetail = action.SawTip
                    ? "枪嘴未命中孔域：已检出枪嘴，但未落入已配置的有效孔位ROI。"
                    : "未取得孔位候选：枪嘴检出数量未知，无法区分未检出与未命中。";
            }
            if (action.SawInvalidLocalization && action.SawLocalizedFrame)
                action.VisualDiagnosticDetail += " 本次区间另有定位无效帧。";
        }

        /// <summary>视觉和真实结束齐全时按拉力使能结算一次，保留原值并等待调用方确认后释放同枪分配屏障。</summary>
        private PlcRivetingActionResult TryComplete(PendingAction action)
        {
            if (action.EndedAt == default || (_forceResultValidationEnabled && action.ForceResultCode == 0)
                || string.IsNullOrEmpty(action.HoleId)) return null;
            bool isOk = !_forceResultValidationEnabled || action.ForceResultCode == 1;
            if ((_holeResolver != null || _expectedHoleProvider != null) && isOk)
                _unacknowledgedOkActions[action.ActionId] = action.GunNumber;
            RemovePending(action);
            return Emit(action, isOk ? PlcRivetingActionStatus.Ok : PlcRivetingActionStatus.Ng,
                isOk ? string.Empty : "本次拉力结果为NG。");
        }

        /// <summary>仅在动作结束后限制视觉补绑及拉力等待；进行中的动作持续等待命中，超时动作不能被迟到证据复活。</summary>
        private void ExpireActions(DateTime now)
        {
            foreach (var action in _pending.ToArray())
            {
                if (_expectedHoleProvider != null && action.EndedAt != default)
                {
                    if (string.IsNullOrEmpty(action.HoleId) && TryBindHole(action, now: now))
                        Emit(action, PlcRivetingActionStatus.WaitingForResult, string.Empty);
                    if (TryComplete(action) != null) continue;
                }
                if (action.EndedAt != default && string.IsNullOrEmpty(action.HoleId) && action.DeferredFrames == null
                    && now - action.EndedAt > _visualTimeout
                    && !(_expectedHoleProvider != null && HasPreviousUnsettledAction(action)))
                    FinishInvalid(action, "拉铆结束后视觉孔位补绑超时（800ms）：" + action.VisualError, PlcRivetingFailureKind.VisualBindingTimeout);
                else if (_forceResultValidationEnabled && action.EndedAt != default
                    && action.ForceResultCode == 0 && now - action.EndedAt > _resultTimeout)
                    FinishInvalid(action, "等待本次拉力结果超时。", PlcRivetingFailureKind.ForceResultTimeout);
            }
        }

        /// <summary>按采集时间释放两秒外的帧及其请求去重记录，避免连续运行积累内存。</summary>
        private void PruneFrames(DateTime now)
        {
            foreach (var frames in _cameras.Values) frames.RemoveAll(frame => frame.CapturedAt < now.AddSeconds(-2));
        }

        /// <summary>移除待结算动作，仅在它仍对应当前寄存器时清除该关联。</summary>
        private void RemovePending(PendingAction action)
        {
            _pending.Remove(action);
            if (_guns.TryGetValue(action.GunNumber, out var state) && ReferenceEquals(state.Action, action)) state.Action = null;
        }

        /// <summary>生成一次终止异常，保留已有孔位、拉力和起止证据用于故障定位。</summary>
        private PlcRivetingActionResult FinishInvalid(PendingAction action, string reason,
            PlcRivetingFailureKind failureKind = PlcRivetingFailureKind.SignalEvidenceInvalidated)
        {
            action.FailureKind = failureKind;
            RemovePending(action);
            return Emit(action, PlcRivetingActionStatus.Invalid, reason);
        }

        /// <summary>记录最新状态并排入不可变关系快照，调用方统一经DrainResults消费。</summary>
        private PlcRivetingActionResult Emit(PendingAction action, PlcRivetingActionStatus status, string reason)
        {
            action.Status = status;
            action.Reason = reason;
            var result = CreateResult(action, status, reason);
            _results.Enqueue(result);
            return result;
        }

        /// <summary>复制动作证据，避免稍后补绑或新动作修改已经发出的状态。</summary>
        private PlcRivetingActionResult CreateResult(PendingAction action, PlcRivetingActionStatus status, string reason)
        {
            return new PlcRivetingActionResult
            {
                WorkpieceSlotId = _workpieceSlotId, GunNumber = action.GunNumber, ActionId = action.ActionId,
                RivetIndex = action.RivetIndex, EndRivetIndex = action.EndRivetIndex, ForceResultCode = action.ForceResultCode,
                ForceResultValidationEnabled = _forceResultValidationEnabled,
                VisualIssue = action.VisualIssue, VisualDiagnosticDetail = action.VisualDiagnosticDetail,
                DiagnosticCameraId = action.DiagnosticCameraId, DiagnosticRequestId = action.DiagnosticRequestId, DiagnosticCapturedAt = action.DiagnosticCapturedAt,
                HoleId = action.HoleId, FailureKind = action.FailureKind, StartedAt = action.StartedAt, EndedAt = action.EndedAt, Status = status, Reason = reason,
                EvidenceCapturedAt = action.EvidenceCapturedAt, EvidenceCameraId = action.EvidenceCameraId,
                EvidenceRequestId = action.EvidenceRequestId, ObservedHoleIds = action.ObservedHoleIds
            };
        }

        /// <summary>物理枪号仅接受1～3，避免PLC通道和配置静默错配。</summary>
        private static void ValidateGunNumber(int gunNumber)
        {
            if (gunNumber < 1 || gunNumber > 3) throw new ArgumentOutOfRangeException(nameof(gunNumber), "枪号必须为1～3。" );
        }

        private sealed class CameraEvidence
        {
            public string CameraId;
            public string RequestId;
            public DateTime CapturedAt;
            public HashSet<string> HoleIds;
            public HashSet<int> AmbiguousGunNumbers;
            public int? DetectedTipCount;
            public bool LocalizationValid;
            public string TipRejectionReason;
            public bool IsInvalidation;
            public readonly Dictionary<int, long> ClaimedActions = new Dictionary<int, long>();
        }

        private sealed class GunState
        {
            public bool IsFinished;
            public DateTime LastObservedAt;
            public DateTime LastEndedAt;
            public PendingAction Action;
        }

        private sealed class PendingAction
        {
            public long ActionId;
            public int GunNumber;
            public ushort RivetIndex;
            public ushort EndRivetIndex;
            public ushort ForceResultCode;
            public string HoleId = string.Empty;
            public string ObservedHoleIds = string.Empty;
            public CameraEvidence[] DeferredFrames; // 已验证的本动作视觉候选，等待前动作SOP结算；不借用其它动作。
            public readonly Dictionary<string, CameraEvidence> CandidateEvidence = new Dictionary<string, CameraEvidence>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, CameraEvidence> LatestPreStartFrames = new Dictionary<string, CameraEvidence>(StringComparer.OrdinalIgnoreCase);
            public string[] ExpectedHoleIds; // 同枪前动作结算后冻结本动作期望，避免后续SOP变化改写归属。
            public DateTime StartedAt;
            public DateTime EndedAt;
            public DateTime CaptureLowerBound;
            public DateTime EvidenceCapturedAt;
            public string EvidenceCameraId;
            public string EvidenceRequestId;
            public PlcRivetingFailureKind FailureKind;
            public PlcVisualIssue VisualIssue;
            public string VisualDiagnosticDetail = string.Empty;
            public string DiagnosticCameraId, DiagnosticRequestId;
            public DateTime DiagnosticCapturedAt;
            public readonly HashSet<string> TipRejectionReasons = new HashSet<string>();
            public bool ConcurrentGunActivity;
            public bool SawFrame, SawLocalizedFrame, SawInvalidLocalization, SawTip, UnknownTipCount, SawOwnCandidate;
            public readonly HashSet<string> OtherGunHoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public string VisualError = "未收到有效采集帧。";
            public PlcRivetingActionStatus Status;
            public string Reason;
        }
    }

    /// <summary>保留结构化证据失效类别，界面无需从原因字符串猜测诊断项。</summary>
    public enum PlcRivetingFailureKind { None, VisualBindingTimeout, ForceResultTimeout, InvalidForceCode, SignalEvidenceInvalidated, InterruptedByNextAction }

    /// <summary>描述视觉绑定失败的证据类别，不等同于已查明现场根因。</summary>
    public enum PlcVisualIssue { None, NoFrame, LocalizationInvalid, NoTip, OutsideHole, GunHoleMismatch, ConcurrentGuns,
        CrossGunAmbiguity, MultipleHoles, PreviousActionPending, NearHoleConflict, Unresolved, TipRejected }

    public enum PlcRivetingActionStatus { Started, WaitingForResult, Ok, Ng, Invalid, WaitingForVisual }

    /// <summary>一次软件编号的物理枪动作证据快照，不承担SOP顺序推进。</summary>
    public sealed class PlcRivetingActionResult
    {
        public string WorkpieceSlotId { get; set; }
        public int GunNumber { get; set; }
        public long ActionId { get; set; }
        public ushort RivetIndex { get; set; }
        public ushort EndRivetIndex { get; set; }
        public ushort ForceResultCode { get; set; }
        /// <summary>生成该动作的周期拉力判定策略；原始结果为0时不会伪造为OK。</summary>
        public bool ForceResultValidationEnabled { get; set; } = true;
        public string HoleId { get; set; }
        public string ObservedHoleIds { get; set; } // 分配前实际ROI候选，近孔按序分配时仍保留诊断依据。
        public DateTime StartedAt { get; set; }
        public DateTime EndedAt { get; set; }
        public DateTime EvidenceCapturedAt { get; set; }
        public string EvidenceCameraId { get; set; }
        public string EvidenceRequestId { get; set; }
        public PlcRivetingFailureKind FailureKind { get; set; }
        public PlcVisualIssue VisualIssue { get; set; }
        public string VisualDiagnosticDetail { get; set; }
        public string DiagnosticCameraId { get; set; }
        public string DiagnosticRequestId { get; set; }
        public DateTime DiagnosticCapturedAt { get; set; }
        public PlcRivetingActionStatus Status { get; set; }
        public string Reason { get; set; }
        public bool IsTerminal => Status == PlcRivetingActionStatus.Ok || Status == PlcRivetingActionStatus.Ng || Status == PlcRivetingActionStatus.Invalid;
    }
}
