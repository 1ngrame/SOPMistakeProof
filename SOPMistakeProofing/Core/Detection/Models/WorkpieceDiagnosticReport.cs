using System;
using System.Collections.Generic;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>结束时冻结的单行诊断，与界面共用诊断生成规则。</summary>
    public sealed class HoleDiagnosticEntry
    {
        public string HoleId { get; set; }
        public int? GunNumber { get; set; }
        public long? ActionId { get; set; }
        public bool IsUnbound { get; set; }
        public HoleDiagnosticRow Diagnostic { get; set; }
    }

    /// <summary>单个工件最终诊断快照；后台保存不再读取实时界面或下一周期。</summary>
    public sealed class WorkpieceDiagnosticReport
    {
        public string WorkpieceSlotId { get; set; }
        public string WorkpieceNumber { get; set; }
        public string ProjectName { get; set; }
        public string SessionId { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public DateTime EndedAtUtc { get; set; }
        public string Result { get; set; }
        public string DetectionMode { get; set; }
        public bool ForceResultValidationEnabled { get; set; } = true;
        public string Conclusion { get; set; }
        public List<PlcGunSignalStatistics> GunSignalStatistics { get; set; } = new List<PlcGunSignalStatistics>();
        public List<HoleDiagnosticEntry> Entries { get; set; } = new List<HoleDiagnosticEntry>();
    }
}
