using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 基于FrmActionEdit中SopActions顺序的SOP孔位状态机。
    /// 输入：RivetingActionDetector输出的一次有效/无效动作事件。
    /// 输出：当前动作是否符合预设SOP孔位顺序。
    /// </summary>
    public class SopSequenceStateMachine
    {
        private readonly List<SopActionItem> _steps;
        private readonly HashSet<string> _completedHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int _currentIndex;

        /// <summary>
        /// 使用FrmActionEdit保存的SOP步骤顺序初始化孔位顺序状态机。
        /// </summary>
        public SopSequenceStateMachine(IEnumerable<SopActionItem> actions)
        {
            _steps = actions == null
                ? new List<SopActionItem>()
                : actions.Where(item => item != null && item.Enabled && HasConfiguredObservation(item))
                         .OrderBy(item => item.StepNo)
                         .Select(item => item.Clone())
                         .ToList();
        }

        public int CurrentStepNo
        {
            get { return CurrentStep == null ? 0 : CurrentStep.StepNo; }
        }

        public SopActionItem CurrentStep
        {
            get
            {
                return _currentIndex >= 0 && _currentIndex < _steps.Count ? _steps[_currentIndex] : null;
            }
        }

        public bool IsCompleted
        {
            get { return _steps.Count > 0 && _currentIndex >= _steps.Count; }
        }

        /// <summary>
        /// 清空已完成孔位记录，并回到SOP第一步。
        /// </summary>
        public void Reset()
        {
            _currentIndex = 0;
            _completedHoleIds.Clear();
        }

        /// <summary>
        /// 将一次拉铆动作事件与当前期望孔位比对，并输出SOP顺序判断结果。
        /// </summary>
        public SopSequenceJudgeResult ProcessAction(RivetingActionEvent actionEvent)
        {
            var expectedStep = CurrentStep;
            var expectedHoleId = GetHoleId(expectedStep);
            var actualHoleId = actionEvent == null ? string.Empty : actionEvent.HoleId;

            if (actionEvent == null || !actionEvent.IsValid)
            {
                return new SopSequenceJudgeResult
                {
                    ResultType = SopSequenceResultType.InvalidAction,
                    ExpectedHoleId = expectedHoleId,
                    ActualHoleId = actualHoleId,
                    ExpectedStepNo = expectedStep == null ? 0 : expectedStep.StepNo,
                    ActualStepNo = actionEvent == null ? 0 : actionEvent.StepNo,
                    ActionEvent = actionEvent,
                    Message = "检测到无效动作，未进入SOP下一步。"
                };
            }

            if (IsCompleted)
            {
                return new SopSequenceJudgeResult
                {
                    ResultType = SopSequenceResultType.Repeated,
                    ExpectedHoleId = string.Empty,
                    ActualHoleId = actualHoleId,
                    ActualStepNo = actionEvent.StepNo,
                    ActionEvent = actionEvent,
                    Message = "SOP已完成，但再次检测到拉铆动作。"
                };
            }

            if (expectedStep == null)
            {
                return new SopSequenceJudgeResult
                {
                    ResultType = SopSequenceResultType.InvalidAction,
                    ActualHoleId = actualHoleId,
                    ActualStepNo = actionEvent.StepNo,
                    ActionEvent = actionEvent,
                    Message = "当前项目未配置可执行的SOP步骤。"
                };
            }

            if (_completedHoleIds.Contains(actualHoleId))
            {
                return new SopSequenceJudgeResult
                {
                    ResultType = SopSequenceResultType.Repeated,
                    ExpectedHoleId = expectedHoleId,
                    ActualHoleId = actualHoleId,
                    ExpectedStepNo = expectedStep.StepNo,
                    ActualStepNo = actionEvent.StepNo,
                    ActionEvent = actionEvent,
                    Message = string.Format("重复拉铆：孔位 {0} 已完成，当前应拉 {1}。", actualHoleId, expectedHoleId)
                };
            }

            if (string.Equals(actualHoleId, expectedHoleId, StringComparison.OrdinalIgnoreCase))
            {
                _completedHoleIds.Add(actualHoleId);
                _currentIndex++;

                var completed = IsCompleted;
                return new SopSequenceJudgeResult
                {
                    ResultType = completed ? SopSequenceResultType.Completed : SopSequenceResultType.StepOk,
                    ExpectedHoleId = expectedHoleId,
                    ActualHoleId = actualHoleId,
                    ExpectedStepNo = expectedStep.StepNo,
                    ActualStepNo = actionEvent.StepNo,
                    NextStepNo = CurrentStepNo,
                    ActionEvent = actionEvent,
                    Message = completed
                        ? "全部SOP孔位已按顺序完成。"
                        : string.Format("孔位 {0} 完成，进入下一步 {1}。", actualHoleId, GetHoleId(CurrentStep))
                };
            }

            return new SopSequenceJudgeResult
            {
                ResultType = SopSequenceResultType.WrongSequence,
                ExpectedHoleId = expectedHoleId,
                ActualHoleId = actualHoleId,
                ExpectedStepNo = expectedStep.StepNo,
                ActualStepNo = actionEvent.StepNo,
                NextStepNo = expectedStep.StepNo,
                ActionEvent = actionEvent,
                Message = string.Format("孔位顺序错误：当前应拉 {0}，实际检测到 {1}。", expectedHoleId, actualHoleId)
            };
        }

        /// <summary>
        /// 从SOP步骤中取得用于顺序比对的孔位编号。
        /// </summary>
        private string GetHoleId(SopActionItem step)
        {
            if (step == null)
            {
                return string.Empty;
            }

            if (step.Roi != null && !string.IsNullOrWhiteSpace(step.Roi.HoleId))
            {
                return step.Roi.HoleId;
            }

            var observation = step.CameraObservations == null
                ? null
                : step.CameraObservations.FirstOrDefault(item => item != null
                    && item.Enabled
                    && item.Roi != null
                    && !string.IsNullOrWhiteSpace(item.Roi.HoleId));
            if (observation != null)
            {
                return observation.Roi.HoleId;
            }

            return step.ActionName ?? string.Empty;
        }

        /// <summary>
        /// 判断SOP步骤是否至少存在一路可用的相机ROI。
        /// </summary>
        private static bool HasConfiguredObservation(SopActionItem step)
        {
            if (step == null)
            {
                return false;
            }

            if (step.Roi != null && step.Roi.IsConfigured)
            {
                return true;
            }

            return step.CameraObservations != null
                   && step.CameraObservations.Any(item => item != null
                       && item.Enabled
                       && item.Roi != null
                       && item.Roi.IsConfigured);
        }
    }
}
