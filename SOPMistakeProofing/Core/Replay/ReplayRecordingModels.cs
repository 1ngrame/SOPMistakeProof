using System;

namespace SOPMistakeProofing.Core.Replay
{
    /// <summary>描述单路录像及其估算时间锚，字段仅包含视觉回放所需信息。</summary>
    public sealed class ReplayRecordingHeader
    {
        public string Kind => "header";
        public int SchemaVersion => 1;
        public string SessionId { get; init; }
        public string CameraId { get; init; }
        public string VideoFileName { get; init; }
        public string ClockSessionId { get; init; }
        public long ClockFrequency { get; init; }
        public long StartedClockTicks { get; init; }
        public DateTime StartedUtc { get; init; }
        public string Alignment => "estimated";
        public string StreamSessionId { get; init; }
        public long? AnchorStreamTimestampMs { get; init; }
        public long? AnchorFrameNumber { get; init; }
        public long? AnchorClockTicks { get; init; }
    }

    /// <summary>保存送检帧元数据和未经 SOP 过滤的 AIDT 原始响应，不引用图像缓冲区。</summary>
    public sealed class ReplayResultRecord
    {
        public string Kind => "result";
        public string RequestId { get; init; }
        public string StreamSessionId { get; init; }
        public long? StreamTimestampMs { get; init; }
        public long? FrameNumber { get; init; }
        public long FrameClockTicks { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }
        public DateTime? RequestStartedUtc { get; init; }
        public long? RequestStartedClockTicks { get; init; }
        public DateTime ReceivedUtc { get; init; }
        public string Status { get; init; }
        public string RawResponse { get; init; }
        public string Error { get; init; }
    }

    /// <summary>标记收尾及已保存、丢失的结果数量；缺少尾行的记录应视为不完整。</summary>
    public sealed class ReplayRecordingFooter
    {
        public string Kind => "footer";
        public DateTime EndedUtc { get; init; }
        public long WrittenResults { get; init; }
        public long DroppedResults { get; init; }
        public bool Complete { get; init; }
        public string Error { get; init; }
    }
}
