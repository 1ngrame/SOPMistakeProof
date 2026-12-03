namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>诊断单元格的语义颜色，界面按证据种类独立着色。</summary>
    public enum HoleDiagnosticTone { Neutral, Ok, VisualWarning, TimingWarning, ForceWarning, SequenceWarning }

    /// <summary>一项证据的文字及颜色，不用颜色替代诊断说明。</summary>
    public sealed class HoleDiagnosticCell
    {
        public string Text { get; set; }
        public HoleDiagnosticTone Tone { get; set; }
    }

    /// <summary>一个孔或未绑定动作的四项独立诊断，保留同时发生的异常。</summary>
    public sealed class HoleDiagnosticRow
    {
        public HoleDiagnosticCell Visual { get; set; }
        public HoleDiagnosticCell Timing { get; set; }
        public HoleDiagnosticCell Force { get; set; }
        public HoleDiagnosticCell Sequence { get; set; }
        public string Reason { get; set; }
        public string Details { get; set; }
        public double? TaktSeconds { get; set; }
        public System.DateTime? CompletedAtUtc { get; set; }
    }
}
