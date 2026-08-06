using System;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 根据SOP完成状态和周期内画面有效性结算一个完整工件。
    /// </summary>
    public sealed class WorkpieceCycleEvaluationService
    {
        /// <summary>
        /// 已完成全部步骤判OK；有动作判定且步骤缺失判NG；画面或动作证据不足判Invalid。
        /// </summary>
        public WorkpieceCycleResult Evaluate(
            string workpieceSlotId,
            DateTime startTimestamp,
            DateTime endTimestamp,
            bool sequenceCompleted,
            bool hasValidVisibility,
            bool hasActionEvaluation,
            string pendingHoleId)
        {
            var result = new WorkpieceCycleResult
            {
                Accepted = true,
                WorkpieceSlotId = workpieceSlotId ?? string.Empty,
                StartTimestamp = startTimestamp,
                EndTimestamp = endTimestamp,
                PendingHoleId = pendingHoleId ?? string.Empty
            };

            if (endTimestamp < startTimestamp)
            {
                result.Status = WorkpieceCycleStatus.Invalid;
                result.Reason = "工件结束时间早于开始时间，周期信号无效。";
                return result;
            }

            if (sequenceCompleted)
            {
                result.Status = WorkpieceCycleStatus.Ok;
                result.Reason = "全部SOP孔位已按顺序完成。";
                return result;
            }

            if (!hasValidVisibility)
            {
                result.Status = WorkpieceCycleStatus.Invalid;
                result.Reason = "周期内没有获得可判定画面，无法确认SOP结果。";
                return result;
            }

            if (!hasActionEvaluation)
            {
                result.Status = WorkpieceCycleStatus.Invalid;
                result.Reason = "周期内没有产生拉铆动作判定证据，无法确认是否漏拉。";
                return result;
            }

            result.Status = WorkpieceCycleStatus.Ng;
            result.Reason = string.IsNullOrWhiteSpace(result.PendingHoleId)
                ? "工件结束时SOP尚未完成。"
                : string.Format("工件结束时孔位{0}及后续步骤尚未完成。", result.PendingHoleId);
            return result;
        }
    }
}
