using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 按相机断线停机、任意有效相机确认即可的规则融合双相机证据。
    /// </summary>
    public sealed class MultiCameraEvidenceFusionService
    {
        /// <summary>
        /// 将同一次事件的两路视觉结果融合为唯一工件级结果，防止重复推进SOP。
        /// </summary>
        public MultiCameraFusionResult Fuse(
            string eventId,
            string workpieceSlotId,
            string expectedHoleId,
            IEnumerable<CameraStepEvidence> evidence)
        {
            var items = (evidence ?? Enumerable.Empty<CameraStepEvidence>())
                .Where(item => item != null)
                .ToList();
            var result = new MultiCameraFusionResult
            {
                EventId = eventId,
                WorkpieceSlotId = workpieceSlotId,
                HoleId = expectedHoleId,
                Evidence = items
            };

            var offline = items.FirstOrDefault(item => item.Status == CameraEvidenceStatus.Offline);
            if (offline != null)
            {
                result.Status = CameraEvidenceStatus.Offline;
                result.Reason = string.Format("{0}离线，停止工件{1}。", offline.CameraId, workpieceSlotId);
                return result;
            }

            var passed = items
                .Where(item => item.Status == CameraEvidenceStatus.Pass)
                .OrderByDescending(item => item.Confidence)
                .FirstOrDefault();
            if (passed != null)
            {
                result.Status = CameraEvidenceStatus.Pass;
                result.ConfirmedCameraId = passed.CameraId;
                result.HoleId = string.IsNullOrWhiteSpace(passed.HoleId) ? expectedHoleId : passed.HoleId;
                result.Reason = string.Format("由{0}确认当前孔位。", passed.CameraId);
                return result;
            }

            if (items.Any(item => item.Status == CameraEvidenceStatus.ValidFail))
            {
                result.Status = CameraEvidenceStatus.ValidFail;
                result.Reason = "至少一路有效画面明确检测到错误孔位。";
                return result;
            }

            result.Status = CameraEvidenceStatus.Invalid;
            result.Reason = "两路相机均未提供足够视觉证据，本次事件不推进SOP。";
            return result;
        }
    }
}
