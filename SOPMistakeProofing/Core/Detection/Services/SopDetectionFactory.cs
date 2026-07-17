using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using DetectionHoleRoi = SOPMistakeProofing.Core.Detection.Models.HoleRoiDefinition;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 将FrmActionEdit保存的SopActionItem转换为实时检测模块使用的配置。
    /// 这是SOP编辑界面和检测逻辑之间的适配层。
    /// </summary>
    public static class SopDetectionFactory
    {
        /// <summary>
        /// 将SOP步骤中的孔位ROI转换为实时动作检测使用的孔位ROI集合。
        /// </summary>
        public static List<DetectionHoleRoi> BuildDetectionHoleRois(IEnumerable<SopActionItem> actions, float outerScale)
        {
            var result = new List<DetectionHoleRoi>();
            if (actions == null)
            {
                return result;
            }

            foreach (var action in actions.Where(item => item != null && item.Enabled && item.Roi != null && item.Roi.IsConfigured)
                                           .OrderBy(item => item.StepNo))
            {
                result.Add(ConvertToDetectionHoleRoi(action, outerScale));
            }

            return result;
        }

        /// <summary>
        /// 根据SOP步骤配置创建拉铆动作事件生成器。
        /// </summary>
        public static RivetingActionDetector BuildActionDetector(IEnumerable<SopActionItem> actions, RivetingActionJudgeConfig config, float outerScale)
        {
            var holes = BuildDetectionHoleRois(actions, outerScale);
            return new RivetingActionDetector(holes, config ?? new RivetingActionJudgeConfig());
        }

        /// <summary>
        /// 将单个SOP步骤转换为检测器内部使用的孔位ROI定义。
        /// </summary>
        private static DetectionHoleRoi ConvertToDetectionHoleRoi(SopActionItem action, float outerScale)
        {
            var roi = action.Roi;
            var core = new RectangleF(roi.X, roi.Y, roi.Width, roi.Height);
            var outer = BuildOuterRoi(core, outerScale <= 1.0f ? 1.8f : outerScale);

            return new DetectionHoleRoi
            {
                HoleId = string.IsNullOrWhiteSpace(roi.HoleId) ? action.ActionName : roi.HoleId,
                StepNo = action.StepNo,
                DisplayName = string.IsNullOrWhiteSpace(roi.HoleName) ? action.ActionName : roi.HoleName,
                CoreRoi = core,
                OuterRoi = outer,
                MinAngleDegrees = roi.AngleMin,
                MaxAngleDegrees = roi.AngleMax,
                MinStayMilliseconds = roi.MinStayMs,
                MaxStayMilliseconds = Math.Max(roi.MinStayMs + 500, action.TimeoutSeconds * 1000),
                Enabled = action.Enabled
            };
        }

        /// <summary>
        /// 以核心ROI中心为基准按比例生成外围ROI。
        /// </summary>
        private static RectangleF BuildOuterRoi(RectangleF core, float scale)
        {
            var centerX = core.Left + core.Width / 2f;
            var centerY = core.Top + core.Height / 2f;
            var width = Math.Max(core.Width, core.Width * scale);
            var height = Math.Max(core.Height, core.Height * scale);

            return new RectangleF(centerX - width / 2f, centerY - height / 2f, width, height);
        }
    }
}
