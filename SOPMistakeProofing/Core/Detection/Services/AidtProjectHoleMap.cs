using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 建立AIDT返回的sequence与项目孔位之间的一对一映射；映射本身不参与完成或顺序判定。
    /// </summary>
    public sealed class AidtProjectHoleMap
    {
        private readonly IReadOnlyDictionary<int, SopActionItem> _actionsBySequence;

        private AidtProjectHoleMap(IReadOnlyDictionary<int, SopActionItem> actionsBySequence)
        {
            _actionsBySequence = actionsBySequence;
        }

        public int Count { get { return _actionsBySequence.Count; } }

        /// <summary>
        /// 按UI配置的AIDT映射序号生成映射，并校验sequence连续且不重复。
        /// </summary>
        public static AidtProjectHoleMap Create(IEnumerable<SopActionItem> actions, int expectedHoleCount)
        {
            var enabledActions = (actions ?? Enumerable.Empty<SopActionItem>())
                .Where(item => item != null && item.Enabled)
                .ToList();
            if (enabledActions.Count != expectedHoleCount)
            {
                throw new InvalidOperationException(string.Format(
                    "项目启用孔位为{0}个，双视频闭环要求{1}个。",
                    enabledActions.Count,
                    expectedHoleCount));
            }

            var map = new Dictionary<int, SopActionItem>();
            foreach (var action in enabledActions)
            {
                var sequence = ResolveSequence(action);
                if (sequence <= 0 || sequence > expectedHoleCount)
                {
                    throw new InvalidOperationException(string.Format(
                        "项目孔位{0}的AIDT物理顺序{1}不在1～{2}范围内。",
                        action.HoleId,
                        sequence,
                        expectedHoleCount));
                }
                if (map.ContainsKey(sequence))
                {
                    throw new InvalidOperationException(string.Format("AIDT物理顺序{0}映射了多个项目孔位。", sequence));
                }
                map.Add(sequence, action.Clone());
            }

            var missing = Enumerable.Range(1, expectedHoleCount).Where(sequence => !map.ContainsKey(sequence)).ToArray();
            if (missing.Length != 0)
            {
                throw new InvalidOperationException("项目缺少AIDT物理顺序：" + string.Join(",", missing));
            }
            return new AidtProjectHoleMap(map);
        }

        /// <summary>返回AIDT物理孔位对应的项目SOP动作。</summary>
        public bool TryGetAction(int aidtSequence, out SopActionItem action)
        {
            return _actionsBySequence.TryGetValue(aidtSequence, out action);
        }

        /// <summary>判断完整AIDT状态是否已确认映射中的全部项目孔位。</summary>
        public bool IsComplete(AidtSopBusinessState state)
        {
            if (state == null || !state.Ready || state.TotalHoles != Count)
            {
                return false;
            }
            var confirmed = new HashSet<int>(state.HoleStates
                .Where(item => item.DeviceConfirmed)
                .Select(item => item.Sequence));
            return _actionsBySequence.Keys.All(confirmed.Contains);
        }

        /// <summary>读取UI配置的AIDT映射序号；旧项目没有映射序号时回退到步骤号。</summary>
        public static int ResolveSequence(SopActionItem action)
        {
            if (action == null)
            {
                return 0;
            }
            return action.LaneOrder > 0 ? action.LaneOrder : action.StepNo;
        }
    }
}
