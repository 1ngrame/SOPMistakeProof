using System;
using System.Collections.Generic;
using System.Drawing;
using SOPMistakeProofing.Core.Camera.Models;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 表示单台相机对一次拉铆事件提供的视觉证据状态。
    /// </summary>
    public enum CameraEvidenceStatus
    {
        Invalid = 0,
        Pass = 1,
        ValidFail = 2,
        Offline = 3
    }

    /// <summary>
    /// 保存一次枪触发事件中单台相机的判定及其证据时间。
    /// </summary>
    public sealed class CameraStepEvidence
    {
        public string EventId { get; set; }

        public string WorkpieceSlotId { get; set; }

        public string CameraId { get; set; }

        public string HoleId { get; set; }

        public DateTime Timestamp { get; set; }

        public CameraEvidenceStatus Status { get; set; }

        public double Confidence { get; set; }

        public string Reason { get; set; }
    }

    /// <summary>
    /// 保存两路相机按“任意一路确认”规则融合后的工件级结果。
    /// </summary>
    public sealed class MultiCameraFusionResult
    {
        public string EventId { get; set; }

        public string WorkpieceSlotId { get; set; }

        public string HoleId { get; set; }

        public CameraEvidenceStatus Status { get; set; }

        public string ConfirmedCameraId { get; set; }

        public string Reason { get; set; }

        public IReadOnlyList<CameraStepEvidence> Evidence { get; set; }
    }

    /// <summary>
    /// 表示边缘角点定位得到的当前工件平移量和可信度。
    /// </summary>
    public sealed class WorkpieceLocalizationResult
    {
        public bool IsValid { get; set; }

        public float OffsetX { get; set; }

        public float OffsetY { get; set; }

        public int ValidCornerCount { get; set; }

        public double Confidence { get; set; }

        public DateTime Timestamp { get; set; }

        public string Reason { get; set; }
    }

    /// <summary>
    /// 表示当前孔位区域是否具备可靠视觉判定条件。
    /// </summary>
    public sealed class FrameVisibilityResult
    {
        public bool IsValid { get; set; }

        public double MeanBrightness { get; set; }

        public double StandardDeviation { get; set; }

        public double ClippedPixelRatio { get; set; }

        public string Reason { get; set; }
    }

    /// <summary>
    /// 保存一次独立拉铆枪开始或完成信号。
    /// </summary>
    public sealed class ToolSignalEvent
    {
        public string EventId { get; set; }

        public string ToolId { get; set; }

        public string WorkpieceSlotId { get; set; }

        public DateTime Timestamp { get; set; }

        public bool IsStartSignal { get; set; }

        public bool IsCompleteSignal { get; set; }

        public bool CycleOk { get; set; }
    }

    /// <summary>
    /// 保存一次枪触发时间窗内属于同一相机的解码帧。
    /// </summary>
    public sealed class CameraTriggerFrameWindow
    {
        public string CameraId { get; set; }

        public DateTime TriggerTimestamp { get; set; }

        public IReadOnlyList<DecodedVideoFrameEventArgs> Frames { get; set; }
    }

    /// <summary>
    /// 表示一个完整工件周期结束时的SOP结算状态。
    /// </summary>
    public enum WorkpieceCycleStatus
    {
        Invalid = 0,
        Ok = 1,
        Ng = 2
    }

    /// <summary>
    /// 保存工件开始、结束信号之间的最终SOP结算结果。
    /// </summary>
    public sealed class WorkpieceCycleResult
    {
        public bool Accepted { get; set; }

        /// <summary>标识本件仅做视觉检测；为false时采用PLC拉铆起止及拉力联合判定。</summary>
        public bool IsVisualOnly { get; set; }

        public string WorkpieceSlotId { get; set; }

        public DateTime StartTimestamp { get; set; }

        public DateTime EndTimestamp { get; set; }

        public WorkpieceCycleStatus Status { get; set; }

        public string PendingHoleId { get; set; }

        public string SequenceErrorHoleIds { get; set; }

        public string Reason { get; set; }
    }
}
