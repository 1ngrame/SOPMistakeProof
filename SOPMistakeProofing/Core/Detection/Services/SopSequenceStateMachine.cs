using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 按孔位所属通路独立推进SOP；旧项目全部归入通路1时保持原严格顺序行为。
    /// </summary>
    public class SopSequenceStateMachine
    {
        private readonly Dictionary<int, List<SopActionItem>> _laneSteps;
        private readonly Dictionary<int, int> _laneIndices;
        private readonly HashSet<string> _completedHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _skippedHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// 使用启用且至少配置一路相机ROI的步骤初始化两条独立通路。
        /// </summary>
        public SopSequenceStateMachine(IEnumerable<SopActionItem> actions)
        {
            var steps = (actions ?? Enumerable.Empty<SopActionItem>())
                .Where(item => item != null && item.Enabled && HasConfiguredObservation(item))
                .Select(item => item.Clone())
                .ToList();
            foreach (var step in steps)
            {
                step.LaneId = NormalizeLaneId(step.LaneId);
                if (step.LaneOrder <= 0)
                {
                    step.LaneOrder = step.StepNo;
                }
            }

            _laneSteps = steps
                .GroupBy(item => item.LaneId)
                .ToDictionary(
                    group => group.Key,
                    group => group.OrderBy(item => item.LaneOrder).ThenBy(item => item.StepNo).ToList());
            _laneIndices = _laneSteps.Keys.ToDictionary(laneId => laneId, laneId => 0);
        }

        public int CurrentStepNo
        {
            get { return CurrentStep == null ? 0 : CurrentStep.StepNo; }
        }

        public SopActionItem CurrentStep
        {
            get { return CurrentSteps.FirstOrDefault(); }
        }

        /// <summary>
        /// 返回每条尚未完成通路当前等待的一个孔位。
        /// </summary>
        public IReadOnlyList<SopActionItem> CurrentSteps
        {
            get
            {
                return _laneSteps.Keys
                    .OrderBy(laneId => laneId)
                    .Select(GetCurrentStep)
                    .Where(step => step != null)
                    .ToList();
            }
        }

        public bool IsCompleted
        {
            get
            {
                return _laneSteps.Count > 0
                       && _laneSteps.Values
                           .SelectMany(steps => steps)
                           .All(step => _completedHoleIds.Contains(GetHoleId(step)));
            }
        }

        /// <summary>
        /// 返回指定通路当前等待的孔位；该通路完成或不存在时返回空。
        /// </summary>
        public SopActionItem GetCurrentStep(int laneId)
        {
            List<SopActionItem> steps;
            int index;
            var normalizedLaneId = NormalizeLaneId(laneId);
            if (!_laneSteps.TryGetValue(normalizedLaneId, out steps)
                || !_laneIndices.TryGetValue(normalizedLaneId, out index)
                || index < 0
                || index >= steps.Count)
            {
                return null;
            }

            return steps[index];
        }

        /// <summary>
        /// 返回所有尚未完成孔位，供整件结束时生成缺失孔位摘要。
        /// </summary>
        public IReadOnlyList<string> GetPendingHoleIds()
        {
            var pending = _skippedHoleIds.OrderBy(id => id, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var lane in _laneSteps.OrderBy(pair => pair.Key))
            {
                var index = _laneIndices[lane.Key];
                pending.AddRange(lane.Value
                    .Skip(index)
                    .Select(GetHoleId)
                    .Where(id => !string.IsNullOrWhiteSpace(id) && !_completedHoleIds.Contains(id)));
            }
            return pending.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>
        /// 清空两条通路的完成记录，并分别回到各自第一步。
        /// </summary>
        public void Reset()
        {
            foreach (var laneId in _laneSteps.Keys.ToList())
            {
                _laneIndices[laneId] = 0;
            }
            _completedHoleIds.Clear();
            _skippedHoleIds.Clear();
        }

        /// <summary>
        /// 按实际孔位确定所属通路，只校验和推进该通路的当前步骤。
        /// </summary>
        public SopSequenceJudgeResult ProcessAction(RivetingActionEvent actionEvent)
        {
            var actualHoleId = actionEvent == null ? string.Empty : actionEvent.HoleId;
            var actualStep = FindStep(actualHoleId);
            var laneId = actualStep == null ? 0 : actualStep.LaneId;
            var expectedStep = laneId == 0 ? CurrentStep : GetCurrentStep(laneId);
            var expectedHoleId = GetHoleId(expectedStep);

            if (actionEvent == null || !actionEvent.IsValid)
            {
                return CreateResult(SopSequenceResultType.InvalidAction, actionEvent, laneId, expectedStep,
                    "检测到无效动作，未进入SOP下一步。");
            }

            if (IsCompleted)
            {
                return CreateResult(SopSequenceResultType.Repeated, actionEvent, laneId, null,
                    "SOP两条通路均已完成，但再次检测到拉铆动作。");
            }

            if (_laneSteps.Count == 0)
            {
                return CreateResult(SopSequenceResultType.InvalidAction, actionEvent, laneId, null,
                    "当前项目未配置可执行的SOP步骤。");
            }

            if (string.IsNullOrWhiteSpace(actualHoleId) || actualStep == null)
            {
                return CreateResult(SopSequenceResultType.InvalidAction, actionEvent, laneId, expectedStep,
                    string.Format("检测孔位 {0} 不属于当前SOP。", string.IsNullOrWhiteSpace(actualHoleId) ? "(空)" : actualHoleId));
            }

            if (_completedHoleIds.Contains(actualHoleId))
            {
                return CreateResult(SopSequenceResultType.Repeated, actionEvent, laneId, expectedStep,
                    string.Format("通路{0}重复拉铆：孔位 {1} 已完成。", laneId, actualHoleId));
            }

            if (expectedStep == null)
            {
                return CreateResult(SopSequenceResultType.WrongSequence, actionEvent, laneId, null,
                    string.Format("通路{0}已经完成，孔位 {1} 不应再次执行。", laneId, actualHoleId));
            }

            if (!string.Equals(actualHoleId, expectedHoleId, StringComparison.OrdinalIgnoreCase))
            {
                var laneSteps = _laneSteps[laneId];
                var currentIndex = _laneIndices[laneId];
                var actualIndex = laneSteps.FindIndex(step =>
                    string.Equals(GetHoleId(step), actualHoleId, StringComparison.OrdinalIgnoreCase));
                if (actualIndex > currentIndex)
                {
                    var skippedHoleIds = laneSteps
                        .Skip(currentIndex)
                        .Take(actualIndex - currentIndex)
                        .Select(GetHoleId)
                        .Where(id => !string.IsNullOrWhiteSpace(id) && !_completedHoleIds.Contains(id))
                        .ToList();
                    foreach (var skippedHoleId in skippedHoleIds)
                    {
                        _skippedHoleIds.Add(skippedHoleId);
                    }
                    _completedHoleIds.Add(actualHoleId);
                    _skippedHoleIds.Remove(actualHoleId);
                    AdvanceLaneIndexPastCompleted(laneId);
                    var recoveredNextStep = GetCurrentStep(laneId);
                    var recoveredResult = CreateResult(
                        SopSequenceResultType.WrongSequence,
                        actionEvent,
                        laneId,
                        expectedStep,
                        string.Format(
                            "通路{0}孔位顺序错误：当前应拉 {1}，实际检测到 {2}；已保留该孔位证据，前序孔位仍等待检测。",
                            laneId,
                            expectedHoleId,
                            actualHoleId));
                    recoveredResult.ActionAccepted = true;
                    recoveredResult.SkippedHoleIds.AddRange(skippedHoleIds);
                    recoveredResult.NextStepNo = recoveredNextStep == null ? 0 : recoveredNextStep.StepNo;
                    return recoveredResult;
                }
                return CreateResult(SopSequenceResultType.WrongSequence, actionEvent, laneId, expectedStep,
                    string.Format("通路{0}孔位顺序错误：当前应拉 {1}，实际检测到 {2}。", laneId, expectedHoleId, actualHoleId));
            }

            _completedHoleIds.Add(actualHoleId);
            _skippedHoleIds.Remove(actualHoleId);
            _laneIndices[laneId]++;
            AdvanceLaneIndexPastCompleted(laneId);
            var nextStep = GetCurrentStep(laneId);
            var completed = IsCompleted;
            var result = CreateResult(completed ? SopSequenceResultType.Completed : SopSequenceResultType.StepOk,
                actionEvent, laneId, expectedStep,
                completed
                    ? "两条SOP通路的全部孔位均已按各自顺序完成。"
                    : nextStep == null
                        ? string.Format("通路{0}已完成，等待另一通路完成。", laneId)
                        : string.Format("通路{0}孔位 {1} 完成，下一孔位为 {2}。", laneId, actualHoleId, GetHoleId(nextStep)));
            result.ActionAccepted = true;
            result.NextStepNo = nextStep == null ? 0 : nextStep.StepNo;
            return result;
        }

        /// <summary>
        /// 当前孔位补检完成后，跳过此前已保留证据的后续孔位，定位到本通路首个未完成孔位。
        /// </summary>
        private void AdvanceLaneIndexPastCompleted(int laneId)
        {
            List<SopActionItem> steps;
            int index;
            if (!_laneSteps.TryGetValue(laneId, out steps)
                || !_laneIndices.TryGetValue(laneId, out index))
            {
                return;
            }

            while (index < steps.Count && _completedHoleIds.Contains(GetHoleId(steps[index])))
            {
                index++;
            }
            _laneIndices[laneId] = index;
        }

        /// <summary>
        /// 创建统一的顺序判断结果并填充通路、期望步骤和实际事件信息。
        /// </summary>
        private static SopSequenceJudgeResult CreateResult(
            SopSequenceResultType resultType,
            RivetingActionEvent actionEvent,
            int laneId,
            SopActionItem expectedStep,
            string message)
        {
            return new SopSequenceJudgeResult
            {
                ResultType = resultType,
                LaneId = laneId,
                ExpectedHoleId = GetHoleId(expectedStep),
                ActualHoleId = actionEvent == null ? string.Empty : actionEvent.HoleId,
                ExpectedStepNo = expectedStep == null ? 0 : expectedStep.StepNo,
                ActualStepNo = actionEvent == null ? 0 : actionEvent.StepNo,
                NextStepNo = expectedStep == null ? 0 : expectedStep.StepNo,
                ActionEvent = actionEvent,
                Message = message
            };
        }

        /// <summary>
        /// 按孔位编号查找其所属步骤，用于确定本次动作应推进哪条通路。
        /// </summary>
        private SopActionItem FindStep(string holeId)
        {
            if (string.IsNullOrWhiteSpace(holeId))
            {
                return null;
            }

            return _laneSteps.Values.SelectMany(items => items)
                .FirstOrDefault(step => string.Equals(GetHoleId(step), holeId, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 将未定义或超出范围的通路编号兼容为通路1。
        /// </summary>
        private static int NormalizeLaneId(int laneId)
        {
            return laneId == 2 ? 2 : 1;
        }

        /// <summary>
        /// 从SOP步骤中取得用于顺序比对的孔位编号。
        /// </summary>
        private static string GetHoleId(SopActionItem step)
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
            return observation == null ? step.ActionName ?? string.Empty : observation.Roi.HoleId;
        }

        /// <summary>
        /// 判断SOP步骤是否至少存在一路可用的相机ROI。
        /// </summary>
        private static bool HasConfiguredObservation(SopActionItem step)
        {
            return step != null
                   && ((step.Roi != null && step.Roi.IsConfigured)
                       || (step.CameraObservations != null
                           && step.CameraObservations.Any(item => item != null
                               && item.Enabled
                               && item.Roi != null
                               && item.Roi.IsConfigured)));
        }
    }
}
