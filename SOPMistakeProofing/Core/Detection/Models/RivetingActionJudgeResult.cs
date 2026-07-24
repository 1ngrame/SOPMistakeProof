namespace SOPMistakeProofing.Core.Detection.Models
{
    public enum RivetingActionStage
    {
        Idle = 0,
        Approaching = 1,
        Holding = 2,
        ValidCandidate = 3,
        Completed = 4,
        Invalid = 5
    }

    /// <summary>
    /// 每帧动作判定结果，用于界面实时显示。
    /// </summary>
    public class RivetingActionJudgeResult
    {
        public RivetingActionStage Stage { get; set; }

        public string CurrentHoleId { get; set; }

        public int HoldMilliseconds { get; set; }

        public bool IsInCoreRoi { get; set; }

        public bool IsInOuterRoi { get; set; }

        public bool IsAngleOk { get; set; }

        public bool IsPointingOk { get; set; }

        public bool IsStable { get; set; }

        public bool IsGunSignalOk { get; set; }

        public string Message { get; set; }

        public RivetingActionEvent CompletedEvent { get; set; }

        public RivetingActionJudgeResult()
        {
            CurrentHoleId = string.Empty;
            Message = string.Empty;
        }
    }
}
