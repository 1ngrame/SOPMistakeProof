using System.Collections.Generic;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Models
{
    public enum SopSequenceResultType
    {
        None = 0,
        StepOk = 1,
        Completed = 2,
        WrongSequence = 3,
        Repeated = 4,
        InvalidAction = 5,
        TentativeSequence = 6
    }

    /// <summary>
    /// SOP孔位顺序校验结果。
    /// </summary>
    public class SopSequenceJudgeResult
    {
        public SopSequenceResultType ResultType { get; set; }

        public bool IsOk
        {
            get { return ResultType == SopSequenceResultType.StepOk || ResultType == SopSequenceResultType.Completed; }
        }

        public bool IsNg
        {
            get { return ResultType == SopSequenceResultType.WrongSequence || ResultType == SopSequenceResultType.Repeated || ResultType == SopSequenceResultType.InvalidAction; }
        }

        /// <summary>表示孔位已提前取得停留证据，但尚未轮到该孔位，因此只作为顺序候选。</summary>
        public bool IsTentative
        {
            get { return ResultType == SopSequenceResultType.TentativeSequence; }
        }

        public string ExpectedHoleId { get; set; }

        public string ActualHoleId { get; set; }

        public int ExpectedStepNo { get; set; }

        public int ActualStepNo { get; set; }

        public int NextStepNo { get; set; }

        /// <summary>
        /// 表示本次实际孔位已被记录并推进状态机；乱序恢复时结果仍为NG。
        /// </summary>
        public bool ActionAccepted { get; set; }

        /// <summary>
        /// 表示本次有效停留属于此前被跨过孔位的补检。
        /// </summary>
        public bool IsSupplementalStay { get; set; }

        /// <summary>
        /// 顺序向前跳跃时被跨过、仍等待有效停留的孔位。
        /// </summary>
        public List<string> SkippedHoleIds { get; set; }

        /// <summary>
        /// 本次动作归属的并行通路编号。
        /// </summary>
        public int LaneId { get; set; }

        public string Message { get; set; }

        public RivetingActionEvent ActionEvent { get; set; }

        public SopSequenceJudgeResult()
        {
            ExpectedHoleId = string.Empty;
            ActualHoleId = string.Empty;
            Message = string.Empty;
            SkippedHoleIds = new List<string>();
        }
    }
}
