using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 按孔位所属通路独立记录枪嘴有效停留；提前停留只作为候选，轮到该孔位后再次停留才正式完成。
    /// </summary>
    public class SopSequenceStateMachine
    {
        private readonly Dictionary<int, List<SopActionItem>> _laneSteps;
        private readonly Dictionary<int, int> _laneIndices;
        private readonly HashSet<string> _completedHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _tentativeHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly bool _requireSequenceCheck;

        /// <summary>
        /// 使用启用且至少配置一路相机ROI的步骤初始化最多三条独立通路。
        /// </summary>
        public SopSequenceStateMachine(IEnumerable<SopActionItem> actions, bool requireSequenceCheck = true)
        {
            _requireSequenceCheck = requireSequenceCheck;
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

        /// <summary>指示当前状态机是否要求每条通路严格按照配置顺序执行。</summary>
        public bool RequireSequenceCheck
        {
            get { return _requireSequenceCheck; }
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
        /// 返回每条通路当前严格等待的顺序孔位。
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

        /// <summary>返回当前状态机中参与SOP判定的去重孔位总数。</summary>
        public int TotalHoleCount
        {
            get
            {
                return _laneSteps.Values
                    .SelectMany(steps => steps)
                    .Select(GetHoleId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count();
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
                || index < 0)
            {
                return null;
            }

            return index < steps.Count ? steps[index] : null;
        }

        /// <summary>
        /// 返回所有尚未按配置顺序正式完成的孔位，其中可能包含提前停留候选。
        /// </summary>
        public IReadOnlyList<string> GetPendingHoleIds()
        {
            var pending = new List<string>();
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

        /// <summary>只读返回实际孔位之前被跨过的未完成孔位；只比较本通路，完整性模式或已完成孔重拉不报跳孔。</summary>
        public IReadOnlyList<string> GetSkippedHoleIds(string actualHoleId)
        {
            if (!_requireSequenceCheck || _completedHoleIds.Contains(actualHoleId ?? string.Empty)) return Array.Empty<string>();
            var actualStep = FindStep(actualHoleId);
            if (actualStep == null) return Array.Empty<string>();
            var steps = _laneSteps[actualStep.LaneId];
            var actualIndex = steps.FindIndex(step => string.Equals(GetHoleId(step), actualHoleId, StringComparison.OrdinalIgnoreCase));
            var currentIndex = _laneIndices[actualStep.LaneId];
            if (actualIndex <= currentIndex) return Array.Empty<string>();
            return steps.Skip(currentIndex).Take(actualIndex - currentIndex).Select(GetHoleId)
                .Where(holeId => !_completedHoleIds.Contains(holeId)).ToArray();
        }

        /// <summary>返回曾提前停留但尚未在正确顺序再次停留的孔位。</summary>
        public IReadOnlyList<string> GetTentativeHoleIds()
        {
            return _tentativeHoleIds
                .Where(id => !_completedHoleIds.Contains(id))
                .OrderBy(id => id, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>返回周期内从未取得停留证据的待执行孔位，不包含已有提前候选的孔位。</summary>
        public IReadOnlyList<string> GetMissingHoleIds()
        {
            return GetPendingHoleIds()
                .Where(id => !_tentativeHoleIds.Contains(id))
                .ToList();
        }

        /// <summary>
        /// 清空各通路的完成记录，并分别回到各自第一步。
        /// </summary>
        public void Reset()
        {
            foreach (var laneId in _laneSteps.Keys.ToList())
            {
                _laneIndices[laneId] = 0;
            }
            _completedHoleIds.Clear();
            _tentativeHoleIds.Clear();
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
                return CreateResult(SopSequenceResultType.StepOk, actionEvent, laneId, actualStep,
                    _requireSequenceCheck
                        ? "SOP所有已配置通路均已完成，后续重复停留不改变已确认顺序。"
                        : "完整性模式已记录全部孔位停留，后续重复停留已忽略。");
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
                return CreateResult(SopSequenceResultType.StepOk, actionEvent, laneId, actualStep,
                    _requireSequenceCheck
                        ? string.Format("通路{0}孔位 {1} 已按顺序完成，后续重复停留不改变结果。", laneId, actualHoleId)
                        : string.Format("完整性模式已忽略重复孔位：通路{0}孔位 {1} 已记录停留。", laneId, actualHoleId));
            }

            if (!_requireSequenceCheck)
            {
                _completedHoleIds.Add(actualHoleId);
                AdvanceLaneIndexPastCompleted(laneId);
                var nextPendingStep = GetCurrentStep(laneId);
                var completenessResult = CreateResult(
                    IsCompleted ? SopSequenceResultType.Completed : SopSequenceResultType.StepOk,
                    actionEvent,
                    laneId,
                    actualStep,
                    IsCompleted
                        ? "全部SOP孔位均已满足停留条件，完整性检查通过。"
                        : string.Format("完整性模式已记录通路{0}孔位 {1} 的有效停留，不校验顺序。", laneId, actualHoleId));
                completenessResult.ActionAccepted = true;
                completenessResult.NextStepNo = nextPendingStep == null ? 0 : nextPendingStep.StepNo;
                return completenessResult;
            }

            if (expectedStep == null)
            {
                return CreateResult(SopSequenceResultType.WrongSequence, actionEvent, laneId, null,
                    string.Format("通路{0}已经完成，孔位 {1} 不应再次记录。", laneId, actualHoleId));
            }

            if (!string.Equals(actualHoleId, expectedHoleId, StringComparison.OrdinalIgnoreCase))
            {
                var laneSteps = _laneSteps[laneId];
                var currentIndex = _laneIndices[laneId];
                var actualIndex = laneSteps.FindIndex(step =>
                    string.Equals(GetHoleId(step), actualHoleId, StringComparison.OrdinalIgnoreCase));
                if (actualIndex > currentIndex)
                {
                    _tentativeHoleIds.Add(actualHoleId);
                    var tentativeResult = CreateResult(
                        SopSequenceResultType.TentativeSequence,
                        actionEvent,
                        laneId,
                        expectedStep,
                        string.Format(
                            "通路{0}顺序待定：当前等待 {1}，孔位 {2} 提前满足停留；本次不推进，轮到该孔位后需再次停留。",
                            laneId,
                            expectedHoleId,
                            actualHoleId));
                    tentativeResult.NextStepNo = expectedStep.StepNo;
                    return tentativeResult;
                }
                return CreateResult(SopSequenceResultType.WrongSequence, actionEvent, laneId, expectedStep,
                    string.Format("通路{0}孔位顺序错误：当前应拉 {1}，实际检测到 {2}。", laneId, expectedHoleId, actualHoleId));
            }

            _completedHoleIds.Add(actualHoleId);
            _tentativeHoleIds.Remove(actualHoleId);
            _laneIndices[laneId]++;
            AdvanceLaneIndexPastCompleted(laneId);
            var nextStep = GetCurrentStep(laneId);
            var completed = IsCompleted;
            var result = CreateResult(completed ? SopSequenceResultType.Completed : SopSequenceResultType.StepOk,
                actionEvent, laneId, expectedStep,
                completed
                        ? "两条SOP通路的全部孔位均已按各自顺序满足停留条件。"
                    : nextStep == null
                        ? string.Format("通路{0}已完成停留检查，等待另一通路。", laneId)
                        : string.Format("通路{0}孔位 {1} 已满足停留，下一孔位为 {2}。", laneId, actualHoleId, GetHoleId(nextStep)));
            result.ActionAccepted = true;
            result.NextStepNo = nextStep == null ? 0 : nextStep.StepNo;
            return result;
        }

        /// <summary>
        /// 跳过游标之后已经记录停留的孔位，定位到本通路下一顺序孔位。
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
            return laneId >= 1 && laneId <= 3 ? laneId : 1;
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
