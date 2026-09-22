using System;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 根据SOP完成状态和顺序结果结算一个完整工件。
    /// </summary>
    public sealed class WorkpieceCycleEvaluationService
    {
        /// <summary>
        /// 正常结束只判OK/NG：全部孔位合格且顺序正常为OK，漏孔、遮挡证据不足或错序为NG；非法周期时间保留Invalid。
        /// </summary>
        public WorkpieceCycleResult Evaluate(
            string workpieceSlotId,
            DateTime startTimestamp,
            DateTime endTimestamp,
            bool sequenceCompleted,
            bool hasValidVisibility,
            bool hasActionEvaluation,
            string pendingHoleId,
            bool requireSequenceCheck = true,
            bool hasSequenceError = false,
            string sequenceErrorHoleIds = "")
        {
            var result = new WorkpieceCycleResult
            {
                Accepted = true,
                WorkpieceSlotId = workpieceSlotId ?? string.Empty,
                StartTimestamp = startTimestamp,
                EndTimestamp = endTimestamp,
                PendingHoleId = pendingHoleId ?? string.Empty,
                SequenceErrorHoleIds = sequenceErrorHoleIds ?? string.Empty
            };

            if (endTimestamp < startTimestamp)
            {
                result.Status = WorkpieceCycleStatus.Invalid;
                result.Reason = "工件结束时间早于开始时间，周期信号无效。";
                return result;
            }

            if (sequenceCompleted)
            {
                if (requireSequenceCheck && hasSequenceError)
                {
                    result.Status = WorkpieceCycleStatus.Ng;
                    result.Reason = string.IsNullOrWhiteSpace(result.SequenceErrorHoleIds)
                        ? "全部孔位均已完成，但周期内存在顺序提前。"
                        : string.Format("全部孔位均已完成，但以下孔位发生顺序提前：{0}。", result.SequenceErrorHoleIds);
                    return result;
                }
                result.Status = WorkpieceCycleStatus.Ok;
                result.Reason = requireSequenceCheck
                    ? "全部SOP孔位已按顺序完成。"
                    : "全部SOP孔位均已完成，完整性检查通过。";
                return result;
            }

            result.Status = WorkpieceCycleStatus.Ng;
            var missingText = string.IsNullOrWhiteSpace(result.PendingHoleId)
                ? string.Empty
                : string.Format("工件结束时以下孔位未满足停留条件：{0}。", result.PendingHoleId);
            var sequenceText = requireSequenceCheck && hasSequenceError
                ? string.IsNullOrWhiteSpace(result.SequenceErrorHoleIds)
                    ? "工件结束时仍存在未按正确顺序复检的提前停留孔位。"
                    : string.Format("工件结束时以下孔位只有提前停留、未按正确顺序再次停留：{0}。", result.SequenceErrorHoleIds)
                : string.Empty;
            result.Reason = string.IsNullOrWhiteSpace(missingText + sequenceText)
                ? "工件结束时仍存在未完成孔位。"
                : missingText + sequenceText;
            return result;
        }
    }
}
