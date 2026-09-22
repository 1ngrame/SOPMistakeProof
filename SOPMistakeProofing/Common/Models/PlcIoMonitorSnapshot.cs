using System;
using System.Collections.Generic;

namespace SOPMistakeProofing.Common.Models
{
    /// <summary>一套PLC的只读监控快照；未知值不能解释为False。</summary>
    public sealed class PlcIoMonitorSnapshot
    {
        public string Name { get; init; }
        public string IpAddress { get; init; }
        public int PollIntervalMilliseconds { get; init; }
        public string Status { get; init; }
        public DateTime? SampledAt { get; init; }
        public IReadOnlyList<PlcIoSignalSnapshot> Signals { get; init; }
    }

    /// <summary>单个Bool地址的实读结果，Value为空时由Error说明原因。</summary>
    public sealed class PlcIoSignalSnapshot
    {
        public string Address { get; init; }
        public string Meaning { get; init; }
        public bool? Value { get; init; }
        public DateTime? SampledAt { get; init; }
        public string Error { get; init; }
    }
}
