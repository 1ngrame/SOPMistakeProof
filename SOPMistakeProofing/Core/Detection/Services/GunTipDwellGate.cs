using System;
using System.Collections.Generic;
using System.Linq;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>按相机和枪轨迹执行进入、连续停留、离开闭环，禁止跨枪或跨相机累计。</summary>
    internal sealed class GunTipDwellGate
    {
        private readonly Dictionary<string, TrackDwellState> _states
            = new Dictionary<string, TrackDwellState>(StringComparer.OrdinalIgnoreCase);
        private readonly List<PendingDualCameraCompletion> _pendingDualCameraCompletions
            = new List<PendingDualCameraCompletion>();
        private readonly Dictionary<string, AdaptiveTrackRequirement> _adaptiveTrackRequirements
            = new Dictionary<string, AdaptiveTrackRequirement>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GunTipHoleEvidence> _holeEvidence
            = new Dictionary<string, GunTipHoleEvidence>(StringComparer.OrdinalIgnoreCase);

        /// <summary>单相机按孔位原时长判定；两个相机则要求各自达标且同孔覆盖区间真实重叠。</summary>
        public GunTipDwellCompletion ObserveAdaptive(
            string cameraId,
            string trackId,
            string requestId,
            string holeId,
            DateTime timestamp,
            int singleCameraRequiredStayMilliseconds,
            int dualCameraRequiredStayMilliseconds,
            int sampleIntervalMilliseconds,
            bool isNewTrack,
            bool trackLost,
            double centerDistancePixels = double.NaN)
        {
            var safeSingleRequirement = Math.Max(100, singleCameraRequiredStayMilliseconds);
            var safeDualRequirement = Math.Max(100, dualCameraRequiredStayMilliseconds);
            var safeSampleInterval = Math.Max(1, sampleIntervalMilliseconds);
            var trackKey = BuildTrackKey(cameraId, trackId);
            AdaptiveTrackRequirement previousRequirement;
            _adaptiveTrackRequirements.TryGetValue(trackKey, out previousRequirement);
            var completion = Observe(
                cameraId,
                trackId,
                requestId,
                holeId,
                timestamp,
                Math.Min(safeSingleRequirement, safeDualRequirement),
                safeSampleInterval,
                isNewTrack,
                trackLost,
                centerDistancePixels,
                safeSingleRequirement);

            var completionSingleRequirement = previousRequirement != null
                                              && completion != null
                                              && string.Equals(
                                                  previousRequirement.HoleId,
                                                  completion.HoleId,
                                                  StringComparison.OrdinalIgnoreCase)
                ? previousRequirement.SingleCameraRequiredStayMilliseconds
                : safeSingleRequirement;
            if (trackLost || string.IsNullOrWhiteSpace(holeId))
            {
                _adaptiveTrackRequirements.Remove(trackKey);
            }
            else
            {
                _adaptiveTrackRequirements[trackKey] = new AdaptiveTrackRequirement
                {
                    HoleId = holeId,
                    SingleCameraRequiredStayMilliseconds = safeSingleRequirement
                };
            }

            CleanupPendingDualCameraCompletions(
                timestamp,
                Math.Max(safeSingleRequirement, safeDualRequirement),
                safeSampleInterval);
            if (completion == null)
            {
                return null;
            }
            if (IsDwellSatisfied(
                    completion.ObservationCount,
                    completion.StartedAt,
                    completion.LastSeenAt,
                    completionSingleRequirement,
                    safeSampleInterval))
            {
                ClearPendingHole(completion.HoleId);
                MarkHoleAccepted(completion.HoleId);
                return completion;
            }
            if (!IsDwellSatisfied(
                    completion.ObservationCount,
                    completion.StartedAt,
                    completion.LastSeenAt,
                    safeDualRequirement,
                    safeSampleInterval))
            {
                return null;
            }

            var candidate = new PendingDualCameraCompletion
            {
                Completion = completion,
                SampleIntervalMilliseconds = safeSampleInterval
            };
            _pendingDualCameraCompletions.RemoveAll(item =>
                string.Equals(item.Completion.HoleId, completion.HoleId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Completion.CameraId, completion.CameraId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(item.Completion.TrackId, completion.TrackId, StringComparison.OrdinalIgnoreCase));

            foreach (var other in _pendingDualCameraCompletions.Where(item =>
                         string.Equals(item.Completion.HoleId, completion.HoleId, StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(item.Completion.CameraId, completion.CameraId, StringComparison.OrdinalIgnoreCase)))
            {
                GunTipDwellCompletion fusedCompletion;
                if (!TryBuildDualCameraCompletion(candidate, other, safeDualRequirement, out fusedCompletion))
                {
                    MarkDualCameraOverlapFailure(completion.HoleId);
                    continue;
                }
                ClearPendingHole(completion.HoleId);
                MarkHoleAccepted(completion.HoleId);
                return fusedCompletion;
            }

            _pendingDualCameraCompletions.Add(candidate);
            return null;
        }

        /// <summary>处理一条轨迹观测；停留达标后明确离开或连续丢失才返回完成证据。</summary>
        public GunTipDwellCompletion Observe(
            string cameraId,
            string trackId,
            string requestId,
            string holeId,
            DateTime timestamp,
            int requiredStayMilliseconds,
            int sampleIntervalMilliseconds,
            bool isNewTrack,
            bool trackLost,
            double centerDistancePixels = double.NaN,
            int evidenceRequiredStayMilliseconds = 0)
        {
            var key = BuildTrackKey(cameraId, trackId);
            TrackDwellState state;
            if (!_states.TryGetValue(key, out state))
            {
                state = new TrackDwellState { CameraId = cameraId ?? string.Empty, TrackId = trackId ?? string.Empty };
                _states[key] = state;
            }
            var safeSampleInterval = Math.Max(1, sampleIntervalMilliseconds);
            var safeEvidenceRequirement = Math.Max(
                100,
                evidenceRequiredStayMilliseconds > 0
                    ? evidenceRequiredStayMilliseconds
                    : requiredStayMilliseconds);
            var maximumGap = TimeSpan.FromMilliseconds(Math.Max(100, safeSampleInterval * 2 + 50));
            if (trackLost)
            {
                GunTipDwellCompletion lostCompletion = null;
                if (state.Hold != null)
                {
                    RecordHoleEvidence(state.Hold, true);
                    if (state.Hold.ReadyForExit)
                    {
                        lostCompletion = CreateCompletion(state, state.Hold);
                    }
                }
                _states.Remove(key);
                return lostCompletion;
            }
            if (string.Equals(state.LastRequestId, requestId, StringComparison.Ordinal))
            {
                return null;
            }
            state.LastRequestId = requestId ?? string.Empty;

            if (state.LastObservedAt != DateTime.MinValue
                && (timestamp <= state.LastObservedAt || timestamp - state.LastObservedAt > maximumGap))
            {
                RecordHoleEvidence(state.Hold, true);
                state.Hold = null;
                state.Armed = false;
            }
            state.LastObservedAt = timestamp;

            if (isNewTrack)
            {
                RecordHoleEvidence(state.Hold, true);
                state.Hold = null;
                // 遮挡恢复时轨迹可能首次就在孔内；允许从该帧开始，但仍必须连续停留并明确离开。
                state.Armed = true;
            }

            var normalizedHoleId = holeId ?? string.Empty;
            var previousHold = state.Hold;
            GunTipDwellCompletion completion = null;
            if (previousHold != null
                && !string.Equals(previousHold.HoleId, normalizedHoleId, StringComparison.OrdinalIgnoreCase))
            {
                RecordHoleEvidence(previousHold, true);
                if (previousHold.ReadyForExit)
                {
                    completion = CreateCompletion(state, previousHold);
                }
                state.Hold = null;
                state.Armed = true;
            }

            if (string.IsNullOrWhiteSpace(normalizedHoleId))
            {
                state.Armed = true;
                return completion;
            }
            if (state.Hold == null && state.Armed)
            {
                state.Hold = new DwellHoldState
                {
                    HoleId = normalizedHoleId,
                    StartedAt = timestamp,
                    LastSeenAt = timestamp,
                    ObservationCount = 1,
                    SampleIntervalMilliseconds = safeSampleInterval,
                    EvidenceRequiredStayMilliseconds = safeEvidenceRequirement,
                    MinimumCenterDistancePixels = NormalizeDistance(centerDistancePixels)
                };
                RecordHoleEvidence(state.Hold, false);
                state.Armed = false;
                return completion;
            }
            if (state.Hold == null
                || !string.Equals(state.Hold.HoleId, normalizedHoleId, StringComparison.OrdinalIgnoreCase))
            {
                return completion;
            }

            state.Hold.LastSeenAt = timestamp;
            state.Hold.ObservationCount++;
            state.Hold.MinimumCenterDistancePixels = SelectMinimumDistance(
                state.Hold.MinimumCenterDistancePixels,
                centerDistancePixels);
            state.Hold.ReadyForExit = IsDwellSatisfied(
                state.Hold.ObservationCount,
                state.Hold.StartedAt,
                state.Hold.LastSeenAt,
                requiredStayMilliseconds,
                safeSampleInterval);
            RecordHoleEvidence(state.Hold, false);
            return completion;
        }

        /// <summary>清空所有轨迹停留状态，用于新工件开始。</summary>
        public void Reset()
        {
            _states.Clear();
            _pendingDualCameraCompletions.Clear();
            _adaptiveTrackRequirements.Clear();
            _holeEvidence.Clear();
        }

        /// <summary>返回指定孔位当前周期的最长连续停留和最小中心距快照，供周期日志分类使用。</summary>
        public GunTipHoleEvidence GetHoleEvidence(string holeId)
        {
            GunTipHoleEvidence evidence;
            if (string.IsNullOrWhiteSpace(holeId) || !_holeEvidence.TryGetValue(holeId, out evidence))
            {
                return null;
            }
            return new GunTipHoleEvidence
            {
                HoleId = evidence.HoleId,
                WasObserved = evidence.WasObserved,
                BestStayMilliseconds = evidence.BestStayMilliseconds,
                RequiredStayMilliseconds = evidence.RequiredStayMilliseconds,
                MinimumCenterDistancePixels = evidence.MinimumCenterDistancePixels,
                ReachedRequiredStay = evidence.ReachedRequiredStay,
                HadClosedAttempt = evidence.HadClosedAttempt,
                HadDualCameraOverlapFailure = evidence.HadDualCameraOverlapFailure,
                WasAccepted = evidence.WasAccepted
            };
        }

        /// <summary>清空指定相机的停留状态，定位失效时禁止沿用旧证据。</summary>
        public void ResetCamera(string cameraId)
        {
            foreach (var pair in _states
                         .Where(item => string.Equals(item.Value.CameraId, cameraId, StringComparison.OrdinalIgnoreCase))
                         .ToList())
            {
                RecordHoleEvidence(pair.Value.Hold, true);
                _states.Remove(pair.Key);
            }
            _pendingDualCameraCompletions.RemoveAll(item =>
                string.Equals(item.Completion.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            foreach (var key in _adaptiveTrackRequirements.Keys
                         .Where(key => key.StartsWith((cameraId ?? string.Empty) + "|", StringComparison.OrdinalIgnoreCase))
                         .ToList())
            {
                _adaptiveTrackRequirements.Remove(key);
            }
        }

        /// <summary>判断抽帧覆盖时间是否达到停留要求，并至少包含两次独立观察。</summary>
        internal static bool IsDwellSatisfied(
            int observationCount,
            DateTime startedAt,
            DateTime lastSeenAt,
            int requiredStayMilliseconds,
            int sampleIntervalMilliseconds)
        {
            if (observationCount < 2 || lastSeenAt < startedAt)
            {
                return false;
            }
            var coveredMilliseconds = (lastSeenAt - startedAt).TotalMilliseconds
                                      + Math.Max(1, sampleIntervalMilliseconds);
            return coveredMilliseconds >= Math.Max(100, requiredStayMilliseconds);
        }

        /// <summary>把当前连续停留汇总到孔位级证据中，保留最长一次而不累计多段短停留。</summary>
        private void RecordHoleEvidence(DwellHoldState hold, bool closedAttempt)
        {
            if (hold == null || string.IsNullOrWhiteSpace(hold.HoleId))
            {
                return;
            }
            GunTipHoleEvidence evidence;
            if (!_holeEvidence.TryGetValue(hold.HoleId, out evidence))
            {
                evidence = new GunTipHoleEvidence { HoleId = hold.HoleId };
                _holeEvidence[hold.HoleId] = evidence;
            }
            var coveredMilliseconds = CalculateCoveredMilliseconds(
                hold.ObservationCount,
                hold.StartedAt,
                hold.LastSeenAt,
                hold.SampleIntervalMilliseconds);
            if (!evidence.WasObserved || coveredMilliseconds > evidence.BestStayMilliseconds)
            {
                evidence.BestStayMilliseconds = coveredMilliseconds;
                evidence.RequiredStayMilliseconds = hold.EvidenceRequiredStayMilliseconds;
                evidence.MinimumCenterDistancePixels = hold.MinimumCenterDistancePixels;
            }
            else if (coveredMilliseconds == evidence.BestStayMilliseconds)
            {
                evidence.MinimumCenterDistancePixels = SelectMinimumDistance(
                    evidence.MinimumCenterDistancePixels,
                    hold.MinimumCenterDistancePixels);
            }
            evidence.WasObserved = true;
            evidence.ReachedRequiredStay = evidence.ReachedRequiredStay || IsDwellSatisfied(
                hold.ObservationCount,
                hold.StartedAt,
                hold.LastSeenAt,
                hold.EvidenceRequiredStayMilliseconds,
                hold.SampleIntervalMilliseconds);
            evidence.HadClosedAttempt = evidence.HadClosedAttempt || closedAttempt;
        }

        /// <summary>将已经被停留门控接受的孔位标记到周期证据中。</summary>
        private void MarkHoleAccepted(string holeId)
        {
            GunTipHoleEvidence evidence;
            if (!string.IsNullOrWhiteSpace(holeId) && _holeEvidence.TryGetValue(holeId, out evidence))
            {
                evidence.WasAccepted = true;
            }
        }

        /// <summary>记录两路相机虽分别达到双目门槛、但有效覆盖区间没有形成足够重叠。</summary>
        private void MarkDualCameraOverlapFailure(string holeId)
        {
            GunTipHoleEvidence evidence;
            if (!string.IsNullOrWhiteSpace(holeId) && _holeEvidence.TryGetValue(holeId, out evidence))
            {
                evidence.HadDualCameraOverlapFailure = true;
            }
        }

        /// <summary>使用门控的采样覆盖口径创建完成证据，并携带连续停留内的最小中心距。</summary>
        private static GunTipDwellCompletion CreateCompletion(TrackDwellState state, DwellHoldState hold)
        {
            return new GunTipDwellCompletion(
                hold.HoleId,
                state.CameraId,
                state.TrackId,
                hold.StartedAt,
                hold.LastSeenAt,
                hold.ObservationCount,
                CalculateCoveredMilliseconds(
                    hold.ObservationCount,
                    hold.StartedAt,
                    hold.LastSeenAt,
                    hold.SampleIntervalMilliseconds),
                hold.MinimumCenterDistancePixels);
        }

        /// <summary>按首末观测跨度加一个采样周期计算门控使用的有效覆盖时间。</summary>
        private static int CalculateCoveredMilliseconds(
            int observationCount,
            DateTime startedAt,
            DateTime lastSeenAt,
            int sampleIntervalMilliseconds)
        {
            if (observationCount < 2 || lastSeenAt < startedAt)
            {
                return 0;
            }
            return (int)Math.Max(
                0D,
                Math.Round((lastSeenAt - startedAt).TotalMilliseconds + Math.Max(1, sampleIntervalMilliseconds)));
        }

        /// <summary>返回两个距离中的有效较小值，过滤NaN、Infinity和负数。</summary>
        private static double SelectMinimumDistance(double first, double second)
        {
            var normalizedFirst = NormalizeDistance(first);
            var normalizedSecond = NormalizeDistance(second);
            if (double.IsNaN(normalizedFirst))
            {
                return normalizedSecond;
            }
            if (double.IsNaN(normalizedSecond))
            {
                return normalizedFirst;
            }
            return Math.Min(normalizedFirst, normalizedSecond);
        }

        /// <summary>把无效中心距统一转换为NaN，避免日志显示Infinity或伪造的零值。</summary>
        private static double NormalizeDistance(double distance)
        {
            return double.IsNaN(distance) || double.IsInfinity(distance) || distance < 0D
                ? double.NaN
                : distance;
        }

        /// <summary>生成相机内唯一的轨迹状态键。</summary>
        private static string BuildTrackKey(string cameraId, string trackId)
        {
            return (cameraId ?? string.Empty) + "|" + (trackId ?? string.Empty);
        }

        /// <summary>清理已不可能与当前观测重叠的双相机候选，避免跨工件或长时间误配。</summary>
        private void CleanupPendingDualCameraCompletions(
            DateTime currentTimestamp,
            int maximumRequiredStayMilliseconds,
            int sampleIntervalMilliseconds)
        {
            var retentionMilliseconds = Math.Max(
                5000,
                maximumRequiredStayMilliseconds * 2 + sampleIntervalMilliseconds * 2);
            _pendingDualCameraCompletions.RemoveAll(item =>
                currentTimestamp > GetCoveredEnd(item)
                && (currentTimestamp - GetCoveredEnd(item)).TotalMilliseconds > retentionMilliseconds);
        }

        /// <summary>验证两个不同相机的同孔证据是否存在足够长的真实重叠区间。</summary>
        private static bool TryBuildDualCameraCompletion(
            PendingDualCameraCompletion first,
            PendingDualCameraCompletion second,
            int requiredOverlapMilliseconds,
            out GunTipDwellCompletion completion)
        {
            completion = null;
            var overlapStart = first.Completion.StartedAt > second.Completion.StartedAt
                ? first.Completion.StartedAt
                : second.Completion.StartedAt;
            var firstCoveredEnd = GetCoveredEnd(first);
            var secondCoveredEnd = GetCoveredEnd(second);
            var overlapCoveredEnd = firstCoveredEnd < secondCoveredEnd ? firstCoveredEnd : secondCoveredEnd;
            if (overlapCoveredEnd <= overlapStart
                || (overlapCoveredEnd - overlapStart).TotalMilliseconds < Math.Max(100, requiredOverlapMilliseconds))
            {
                return false;
            }

            var ordered = new[] { first, second }
                .OrderBy(item => item.Completion.CameraId, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            completion = new GunTipDwellCompletion(
                first.Completion.HoleId,
                ordered[0].Completion.CameraId + "+" + ordered[1].Completion.CameraId,
                ordered[0].Completion.TrackId + "+" + ordered[1].Completion.TrackId,
                overlapStart,
                overlapCoveredEnd,
                Math.Min(first.Completion.ObservationCount, second.Completion.ObservationCount),
                (int)Math.Max(0D, Math.Round((overlapCoveredEnd - overlapStart).TotalMilliseconds)),
                SelectMinimumDistance(
                    first.Completion.MinimumCenterDistancePixels,
                    second.Completion.MinimumCenterDistancePixels));
            return true;
        }

        /// <summary>返回抽帧证据覆盖区间的右端点，包含最后一帧所代表的采样周期。</summary>
        private static DateTime GetCoveredEnd(PendingDualCameraCompletion candidate)
        {
            return candidate.Completion.LastSeenAt.AddMilliseconds(candidate.SampleIntervalMilliseconds);
        }

        /// <summary>某孔位已被接受后移除其未决双相机候选，禁止旧证据再次配对。</summary>
        private void ClearPendingHole(string holeId)
        {
            _pendingDualCameraCompletions.RemoveAll(item =>
                string.Equals(item.Completion.HoleId, holeId, StringComparison.OrdinalIgnoreCase));
        }

        private sealed class TrackDwellState
        {
            public string CameraId { get; set; } = string.Empty;

            public string TrackId { get; set; } = string.Empty;

            public string LastRequestId { get; set; } = string.Empty;

            public DateTime LastObservedAt { get; set; } = DateTime.MinValue;

            public bool Armed { get; set; }

            public DwellHoldState Hold { get; set; }
        }

        private sealed class DwellHoldState
        {
            public string HoleId { get; set; } = string.Empty;

            public DateTime StartedAt { get; set; }

            public DateTime LastSeenAt { get; set; }

            public int ObservationCount { get; set; }

            public bool ReadyForExit { get; set; }

            public int SampleIntervalMilliseconds { get; set; }

            public int EvidenceRequiredStayMilliseconds { get; set; }

            public double MinimumCenterDistancePixels { get; set; } = double.NaN;
        }

        private sealed class PendingDualCameraCompletion
        {
            public GunTipDwellCompletion Completion { get; set; }

            public int SampleIntervalMilliseconds { get; set; }
        }

        private sealed class AdaptiveTrackRequirement
        {
            public string HoleId { get; set; } = string.Empty;

            public int SingleCameraRequiredStayMilliseconds { get; set; }
        }

    }

    /// <summary>保存同一相机、同一枪轨迹完成进入停留离开闭环后的证据。</summary>
    internal sealed class GunTipDwellCompletion
    {
        /// <summary>创建一条可提交给SOP状态机的枪嘴闭环证据。</summary>
        public GunTipDwellCompletion(
            string holeId,
            string cameraId,
            string trackId,
            DateTime startedAt,
            DateTime lastSeenAt,
            int observationCount,
            int holdMilliseconds = 0,
            double minimumCenterDistancePixels = double.NaN)
        {
            HoleId = holeId ?? string.Empty;
            CameraId = cameraId ?? string.Empty;
            TrackId = trackId ?? string.Empty;
            StartedAt = startedAt;
            LastSeenAt = lastSeenAt;
            ObservationCount = observationCount;
            HoldMilliseconds = Math.Max(0, holdMilliseconds);
            MinimumCenterDistancePixels = minimumCenterDistancePixels;
        }

        public string HoleId { get; }

        public string CameraId { get; }

        public string TrackId { get; }

        public DateTime StartedAt { get; }

        public DateTime LastSeenAt { get; }

        public int ObservationCount { get; }

        public int HoldMilliseconds { get; }

        public double MinimumCenterDistancePixels { get; }
    }

    /// <summary>保存一个孔位在当前周期内最长连续停留尝试的日志证据。</summary>
    internal sealed class GunTipHoleEvidence
    {
        public string HoleId { get; set; } = string.Empty;

        public bool WasObserved { get; set; }

        public int BestStayMilliseconds { get; set; }

        public int RequiredStayMilliseconds { get; set; }

        public double MinimumCenterDistancePixels { get; set; } = double.NaN;

        public bool ReachedRequiredStay { get; set; }

        public bool HadClosedAttempt { get; set; }

        public bool HadDualCameraOverlapFailure { get; set; }

        public bool WasAccepted { get; set; }
    }
}
