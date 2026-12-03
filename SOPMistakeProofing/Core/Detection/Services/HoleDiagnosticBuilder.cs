using System;
using System.Collections.Generic;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>仅按结构化动作证据生成诊断，不把未知孔位或未知原因解释成模型漏检。</summary>
    public static class HoleDiagnosticBuilder
    {
        /// <summary>分别生成视觉、起止、拉力和顺序状态；未绑定动作独立呈现，不归因到任意缺孔。</summary>
        public static HoleDiagnosticRow Build(bool plcMode, bool cycleActive, bool completed,
            bool visualObserved, bool sequenceError, bool sequenceChecked, bool requireSequenceCheck,
            PlcRivetingActionResult action, bool unboundAction = false, string sequenceDetail = null,
            bool forceResultValidationEnabled = true)
        {
            var reasons = new List<string>();
            var row = new HoleDiagnosticRow();
            if (!plcMode)
            {
                row.Visual = BuildVisualOnly(cycleActive, completed, visualObserved, reasons);
                row.Timing = Cell("不适用");
                row.Force = Cell("不适用");
            }
            else
            {
                row.Visual = BuildPlcVisual(cycleActive, visualObserved, action, unboundAction, reasons);
                row.Timing = BuildTiming(cycleActive, action, reasons);
                row.Force = (action?.ForceResultValidationEnabled ?? forceResultValidationEnabled)
                    ? BuildForce(cycleActive, action, reasons) : Cell("未启用");
                if (action != null && !string.IsNullOrWhiteSpace(action.Reason))
                    reasons.Add("动作说明：" + action.Reason);
            }
            row.Sequence = BuildSequence(sequenceError, sequenceChecked, requireSequenceCheck,
                unboundAction, reasons);
            if (sequenceError && !string.IsNullOrWhiteSpace(sequenceDetail))
            {
                reasons.Remove("违反配置的孔位检测顺序");
                reasons.Insert(0, sequenceDetail);
            }
            if (plcMode && !unboundAction && action?.Status == PlcRivetingActionStatus.Ok)
                reasons.Insert(0, action.ForceResultValidationEnabled
                    ? "作业已完成（三项合格）" : "作业已完成（视觉及起止合格，拉力未启用）");
            row.Reason = reasons.Count == 0 ? completed ? "本孔已完成" : "等待动作确认" : string.Join("；", reasons);
            row.Details = row.Reason;
            if (action != null)
                row.Details += $"\r\nPLC枪{action.GunNumber} / 动作{action.ActionId} / 拉力原值{action.ForceResultCode}"
                    + $"\r\n开始：{(action.StartedAt == default ? "未记录" : action.StartedAt.ToLocalTime().ToString("HH:mm:ss.fff"))}"
                    + $" / 结束：{(action.EndedAt == default ? "未记录" : action.EndedAt.ToLocalTime().ToString("HH:mm:ss.fff"))}"
                    + (string.IsNullOrWhiteSpace(action.DiagnosticRequestId) ? string.Empty
                        : $"\r\n最近诊断帧：{action.DiagnosticCameraId} {action.DiagnosticCapturedAt.ToLocalTime():HH:mm:ss.fff} request_id={action.DiagnosticRequestId}");
            return row;
        }

        /// <summary>视觉模式只描述观察及停留完成状态，不制造PLC证据异常。</summary>
        private static HoleDiagnosticCell BuildVisualOnly(bool active, bool completed, bool observed, List<string> reasons)
        {
            if (completed) return Cell("完成", HoleDiagnosticTone.Ok);
            if (observed)
            {
                if (active) return Cell("观察中");
                reasons.Add("已观察到孔位，视觉停留条件未完成");
                return Cell("停留未完成", HoleDiagnosticTone.VisualWarning);
            }
            if (!active) reasons.Add("未取得本孔的有效视觉完成证据，无法仅据此认定模型漏检");
            return Cell(active ? "待检测" : "未确认");
        }

        /// <summary>PLC模式只有实际孔位绑定才确认视觉；未知动作保留孔位未知的边界。</summary>
        private static HoleDiagnosticCell BuildPlcVisual(bool active, bool observed, PlcRivetingActionResult action,
            bool unbound, List<string> reasons)
        {
            if (action != null && !string.IsNullOrWhiteSpace(action.HoleId))
                return Cell("命中", HoleDiagnosticTone.Ok);
            if (unbound)
            {
                if (!string.IsNullOrWhiteSpace(action?.VisualDiagnosticDetail))
                {
                    reasons.Add(action.VisualDiagnosticDetail);
                    reasons.Add("孔位未知，不能将该动作归因到任意未完成孔位");
                    var text = action.VisualIssue == PlcVisualIssue.GunHoleMismatch ? "枪号不符"
                        : action.VisualIssue == PlcVisualIssue.ConcurrentGuns ? "归属不明"
                        : action.VisualIssue == PlcVisualIssue.CrossGunAmbiguity ? "ROI重叠"
                        : action.VisualIssue == PlcVisualIssue.MultipleHoles ? "多孔冲突"
                        : action.VisualIssue == PlcVisualIssue.NoFrame ? "无有效帧"
                        : action.VisualIssue == PlcVisualIssue.LocalizationInvalid ? "定位无效"
                        : action.VisualIssue == PlcVisualIssue.NoTip ? "无枪嘴"
                        : action.VisualIssue == PlcVisualIssue.TipRejected ? "枪嘴无效"
                        : action.VisualIssue == PlcVisualIssue.OutsideHole ? "孔域未中"
                        : action.VisualIssue == PlcVisualIssue.PreviousActionPending ? "等待前件"
                        : action.VisualIssue == PlcVisualIssue.NearHoleConflict ? "近孔冲突" : "未绑定";
                    return Cell(text, action.IsTerminal || !active || action.VisualIssue == PlcVisualIssue.GunHoleMismatch
                        || action.VisualIssue == PlcVisualIssue.CrossGunAmbiguity ? HoleDiagnosticTone.VisualWarning : HoleDiagnosticTone.Neutral);
                }
                reasons.Add("孔位未知，不能将该动作归因到任意未完成孔位");
                if (action != null && action.EndedAt != default && (action.IsTerminal || !active))
                {
                    reasons.Add("本次动作未取得有效视觉孔位绑定");
                    return Cell("绑定失败", HoleDiagnosticTone.VisualWarning);
                }
                return Cell(active && action != null ? "等待绑定" : "未确认");
            }
            reasons.Add(active ? "等待本孔绑定有效拉铆动作" : "本孔未取得动作证据（原因尚未确认）；请查看未绑定动作，不能直接认定视觉漏检");
            return Cell(active && observed ? "已观察" : active ? "待检测" : "未确认");
        }

        /// <summary>起止按真实时间字段判定，尚在进行的动作保持等待状态。</summary>
        private static HoleDiagnosticCell BuildTiming(bool active, PlcRivetingActionResult action, List<string> reasons)
        {
            if (action == null) return Cell("未确认");
            if (action.FailureKind == PlcRivetingFailureKind.SignalEvidenceInvalidated)
            {
                reasons.Add("PLC读取/复核失败：动作证据失效；" + (action.Reason ?? "请核对PLC连接及地址"));
                return Cell("证据失效", HoleDiagnosticTone.TimingWarning);
            }
            bool started = action.StartedAt != default;
            bool ended = action.EndedAt != default;
            if (started && ended)
            {
                if (action.EndedAt >= action.StartedAt) return Cell("已确认", HoleDiagnosticTone.Ok);
                reasons.Add("拉铆结束时间早于开始时间");
                return Cell("时间异常", HoleDiagnosticTone.TimingWarning);
            }
            if (ended)
            {
                reasons.Add("缺少有效拉铆开始信号");
                return Cell("缺开始", HoleDiagnosticTone.TimingWarning);
            }
            if (started)
            {
                if (active && !action.IsTerminal) return Cell("等待结束");
                reasons.Add(action.FailureKind == PlcRivetingFailureKind.InterruptedByNextAction ? "缺少拉铆结束：新动作已开始，上次结束信号未记录" : "缺少有效拉铆结束信号");
                return Cell("缺结束", HoleDiagnosticTone.TimingWarning);
            }
            return Cell("未确认");
        }

        /// <summary>拉力只依据原始编码和动作阶段诊断，不从原因文字推断超时或NG。</summary>
        private static HoleDiagnosticCell BuildForce(bool active, PlcRivetingActionResult action, List<string> reasons)
        {
            if (action == null) return Cell("未确认");
            if (action.ForceResultCode == 1) return Cell("OK", HoleDiagnosticTone.Ok);
            if (action.ForceResultCode == 2)
            {
                reasons.Add("PLC拉力结果NG（原始值2）");
                return Cell("NG", HoleDiagnosticTone.ForceWarning);
            }
            if (action.ForceResultCode > 2)
            {
                reasons.Add("PLC拉力结果编码无效（原始值" + action.ForceResultCode + "）");
                return Cell("编码无效", HoleDiagnosticTone.ForceWarning);
            }
            if (action.FailureKind == PlcRivetingFailureKind.ForceResultTimeout)
            {
                reasons.Add("等待本次拉力结果超时");
                return Cell("结果超时", HoleDiagnosticTone.ForceWarning);
            }
            if (action.EndedAt != default && (action.IsTerminal || !active))
            {
                reasons.Add(action.FailureKind == PlcRivetingFailureKind.InterruptedByNextAction
                    ? "拉力结果缺失：下一次动作已开始，上次结果未取得"
                    : action.FailureKind == PlcRivetingFailureKind.VisualBindingTimeout
                        ? "拉力未取得：视觉补绑已超时，动作提前终止；不能视为拉力NG或已等满拉力超时"
                        : "动作已结束但未取得有效拉力结果");
                return Cell("结果缺失", HoleDiagnosticTone.ForceWarning);
            }
            return Cell(active && !action.IsTerminal ? "等待结果" : "未确认");
        }

        /// <summary>顺序独立于三项动作证据；未绑定动作不宣称已经通过顺序校验。</summary>
        private static HoleDiagnosticCell BuildSequence(bool error, bool checkedSequence, bool required,
            bool unbound, List<string> reasons)
        {
            if (!required) return Cell("不校验");
            if (error)
            {
                reasons.Add("违反配置的孔位检测顺序");
                return Cell("错误", HoleDiagnosticTone.SequenceWarning);
            }
            if (unbound) return Cell("未确认");
            return checkedSequence ? Cell("通过", HoleDiagnosticTone.Ok) : Cell("待确认");
        }

        /// <summary>集中创建单元格，默认未知或等待状态不带故障色。</summary>
        private static HoleDiagnosticCell Cell(string text, HoleDiagnosticTone tone = HoleDiagnosticTone.Neutral)
        {
            return new HoleDiagnosticCell { Text = text, Tone = tone };
        }
    }
}
