using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>在单台相机内为每个枪嘴维护短时轨迹，避免多把枪共享停留证据。</summary>
    internal sealed class GunTipTracker
    {
        private readonly Dictionary<string, CameraTrackState> _cameraStates
            = new Dictionary<string, CameraTrackState>(StringComparer.OrdinalIgnoreCase);

        /// <summary>按当前帧位置更新单相机轨迹，并返回可信匹配及已经失效的轨迹。</summary>
        public GunTipTrackingFrame Update(
            string cameraId,
            DateTime timestamp,
            IReadOnlyList<PointF> points,
            double maximumMatchDistancePixels,
            double ambiguityMarginPixels,
            int retentionMilliseconds)
        {
            var normalizedCameraId = string.IsNullOrWhiteSpace(cameraId) ? "CAM" : cameraId.Trim();
            CameraTrackState cameraState;
            if (!_cameraStates.TryGetValue(normalizedCameraId, out cameraState))
            {
                cameraState = new CameraTrackState();
                _cameraStates[normalizedCameraId] = cameraState;
            }
            if (cameraState.LastFrameTimestamp != DateTime.MinValue && timestamp <= cameraState.LastFrameTimestamp)
            {
                return GunTipTrackingFrame.Ignored;
            }
            cameraState.LastFrameTimestamp = timestamp;

            var safeRetention = Math.Max(100, retentionMilliseconds);
            var lostTrackIds = cameraState.Tracks.Values
                .Where(track => timestamp - track.LastSeenAt > TimeSpan.FromMilliseconds(safeRetention))
                .Select(track => track.TrackId)
                .ToList();
            foreach (var trackId in lostTrackIds)
            {
                cameraState.Tracks.Remove(trackId);
            }

            var currentPoints = points ?? Array.Empty<PointF>();
            var observations = MatchExistingTracks(
                cameraState,
                normalizedCameraId,
                timestamp,
                currentPoints,
                Math.Max(1D, maximumMatchDistancePixels),
                Math.Max(0D, ambiguityMarginPixels),
                lostTrackIds);
            return new GunTipTrackingFrame(observations, lostTrackIds, false);
        }

        /// <summary>清空全部相机轨迹，用于开始新工件或新的离线视频。</summary>
        public void Reset()
        {
            _cameraStates.Clear();
        }

        /// <summary>清空指定相机轨迹，并返回需要同步丢弃的轨迹编号。</summary>
        public IReadOnlyList<string> ResetCamera(string cameraId)
        {
            CameraTrackState state;
            if (!_cameraStates.TryGetValue(cameraId ?? string.Empty, out state))
            {
                return Array.Empty<string>();
            }
            _cameraStates.Remove(cameraId);
            return state.Tracks.Keys.ToList();
        }

        /// <summary>用距离唯一性完成贪心匹配；交叉区域存在歧义时拒绝延续旧轨迹。</summary>
        private static IReadOnlyList<TrackedGunTip> MatchExistingTracks(
            CameraTrackState cameraState,
            string cameraId,
            DateTime timestamp,
            IReadOnlyList<PointF> points,
            double maximumDistance,
            double ambiguityMargin,
            ICollection<string> lostTrackIds)
        {
            var ambiguousPointIndexes = new HashSet<int>();
            var invalidatedTrackIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<TrackMatchCandidate>();
            for (var pointIndex = 0; pointIndex < points.Count; pointIndex++)
            {
                var pointCandidates = cameraState.Tracks.Values
                    .Select(track => new TrackMatchCandidate(track, pointIndex, Distance(track.LastPoint, points[pointIndex])))
                    .Where(candidate => candidate.Distance <= maximumDistance)
                    .OrderBy(candidate => candidate.Distance)
                    .ToList();
                if (pointCandidates.Count > 1
                    && pointCandidates[1].Distance - pointCandidates[0].Distance < ambiguityMargin)
                {
                    ambiguousPointIndexes.Add(pointIndex);
                    foreach (var candidate in pointCandidates)
                    {
                        invalidatedTrackIds.Add(candidate.Track.TrackId);
                    }
                    continue;
                }
                candidates.AddRange(pointCandidates);
            }
            foreach (var trackId in invalidatedTrackIds)
            {
                cameraState.Tracks.Remove(trackId);
                if (!lostTrackIds.Contains(trackId))
                {
                    lostTrackIds.Add(trackId);
                }
            }

            var assignedTracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var assignedPoints = new HashSet<int>();
            var observations = new List<TrackedGunTip>();
            foreach (var candidate in candidates.OrderBy(item => item.Distance))
            {
                if (invalidatedTrackIds.Contains(candidate.Track.TrackId)
                    || ambiguousPointIndexes.Contains(candidate.PointIndex)
                    || assignedPoints.Contains(candidate.PointIndex)
                    || assignedTracks.Contains(candidate.Track.TrackId))
                {
                    continue;
                }
                candidate.Track.LastPoint = points[candidate.PointIndex];
                candidate.Track.LastSeenAt = timestamp;
                assignedPoints.Add(candidate.PointIndex);
                assignedTracks.Add(candidate.Track.TrackId);
                observations.Add(new TrackedGunTip(candidate.Track.TrackId, candidate.Track.LastPoint, false));
            }

            for (var pointIndex = 0; pointIndex < points.Count; pointIndex++)
            {
                if (assignedPoints.Contains(pointIndex) || ambiguousPointIndexes.Contains(pointIndex))
                {
                    continue;
                }
                var trackId = cameraId + "-G" + (++cameraState.NextTrackNumber);
                var track = new GunTipTrackState
                {
                    TrackId = trackId,
                    LastPoint = points[pointIndex],
                    LastSeenAt = timestamp
                };
                cameraState.Tracks[trackId] = track;
                observations.Add(new TrackedGunTip(trackId, track.LastPoint, true));
            }
            return observations;
        }

        /// <summary>计算两个枪嘴点之间的欧氏像素距离。</summary>
        private static double Distance(PointF first, PointF second)
        {
            var deltaX = first.X - second.X;
            var deltaY = first.Y - second.Y;
            return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
        }

        private sealed class CameraTrackState
        {
            public Dictionary<string, GunTipTrackState> Tracks { get; }
                = new Dictionary<string, GunTipTrackState>(StringComparer.OrdinalIgnoreCase);

            public DateTime LastFrameTimestamp { get; set; } = DateTime.MinValue;

            public int NextTrackNumber { get; set; }
        }

        private sealed class GunTipTrackState
        {
            public string TrackId { get; set; } = string.Empty;

            public PointF LastPoint { get; set; }

            public DateTime LastSeenAt { get; set; }
        }

        private sealed class TrackMatchCandidate
        {
            /// <summary>保存一组轨迹与当前点的候选匹配距离。</summary>
            public TrackMatchCandidate(GunTipTrackState track, int pointIndex, double distance)
            {
                Track = track;
                PointIndex = pointIndex;
                Distance = distance;
            }

            public GunTipTrackState Track { get; }

            public int PointIndex { get; }

            public double Distance { get; }
        }
    }

    /// <summary>表示一帧中已经确定身份的枪嘴位置。</summary>
    internal sealed class TrackedGunTip
    {
        /// <summary>创建一条可信的枪嘴轨迹观测。</summary>
        public TrackedGunTip(string trackId, PointF point, bool isNewTrack)
        {
            TrackId = trackId;
            Point = point;
            IsNewTrack = isNewTrack;
        }

        public string TrackId { get; }

        public PointF Point { get; }

        public bool IsNewTrack { get; }
    }

    /// <summary>保存单帧轨迹更新后的有效观测和失效轨迹。</summary>
    internal sealed class GunTipTrackingFrame
    {
        public static GunTipTrackingFrame Ignored { get; }
            = new GunTipTrackingFrame(Array.Empty<TrackedGunTip>(), Array.Empty<string>(), true);

        /// <summary>创建一帧枪嘴轨迹匹配结果。</summary>
        public GunTipTrackingFrame(
            IReadOnlyList<TrackedGunTip> observations,
            IReadOnlyList<string> lostTrackIds,
            bool ignoredOutOfOrder)
        {
            Observations = observations ?? Array.Empty<TrackedGunTip>();
            LostTrackIds = lostTrackIds ?? Array.Empty<string>();
            IgnoredOutOfOrder = ignoredOutOfOrder;
        }

        public IReadOnlyList<TrackedGunTip> Observations { get; }

        public IReadOnlyList<string> LostTrackIds { get; }

        public bool IgnoredOutOfOrder { get; }
    }
}
