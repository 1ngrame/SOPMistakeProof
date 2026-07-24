using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 拉铆动作事件生成器。
    /// 输入逐帧枪嘴位置/角度，输出一次视觉有效拉铆动作事件。
    /// 
    /// 判定规则：
    /// 1. 枪嘴先进入目标孔位外围ROI；
    /// 2. 再进入目标孔位核心ROI；
    /// 3. 枪体角度符合要求；
    /// 4. 枪嘴方向指向孔位中心；
    /// 5. 在核心ROI内稳定停留达到阈值；
    /// 6. 停留时间处于合理范围；
    /// 7. 最后离开核心ROI后生成完成事件。
    /// </summary>
    public class RivetingActionDetector
    {
        private readonly List<HoleRoiDefinition> _holes;
        private readonly RivetingActionJudgeConfig _config;
        private readonly Queue<NozzleFrameObservation> _holdingFrames = new Queue<NozzleFrameObservation>();

        private RivetingActionStage _stage = RivetingActionStage.Idle;
        private HoleRoiDefinition _currentHole;
        private DateTime _enterTime;
        private DateTime _holdStartTime;
        private DateTime _holdQualifiedTime;
        private DateTime _gunStartTime;
        private DateTime _gunStopTime;
        private bool _hasOuterEntered;
        private bool _isValidCandidate;
        private bool _hasGunStartSignal;
        private bool _hasGunStopSignal;
        private int _lostFrames;

        /// <summary>
        /// 使用孔位ROI集合和判定参数初始化拉铆动作事件生成器。
        /// </summary>
        public RivetingActionDetector(IEnumerable<HoleRoiDefinition> holes, RivetingActionJudgeConfig config)
        {
            _holes = holes == null ? new List<HoleRoiDefinition>() : holes.Where(item => item != null && item.Enabled).ToList();
            _config = config ?? new RivetingActionJudgeConfig();
        }

        /// <summary>
        /// 处理单帧枪嘴观测结果，并返回当前动作阶段或完成事件。
        /// </summary>
        public RivetingActionJudgeResult ProcessFrame(NozzleFrameObservation observation)
        {
            var result = new RivetingActionJudgeResult
            {
                Stage = _stage
            };

            if (observation == null || !observation.IsDetected || observation.Confidence < _config.MinConfidence)
            {
                return ProcessInvalidFrame(observation == null ? DateTime.Now : observation.Timestamp, "未检测到有效枪嘴");
            }

            var outerHole = FindOuterHole(observation.NozzleCenter);
            var coreHole = FindCoreHole(observation.NozzleCenter);
            var candidateHole = coreHole ?? outerHole;

            result.IsInOuterRoi = outerHole != null;
            result.IsInCoreRoi = coreHole != null;
            result.CurrentHoleId = candidateHole == null ? string.Empty : candidateHole.HoleId;

            switch (_stage)
            {
                case RivetingActionStage.Idle:
                    return ProcessIdle(observation, outerHole, coreHole);

                case RivetingActionStage.Approaching:
                    return ProcessApproaching(observation, outerHole, coreHole);

                case RivetingActionStage.Holding:
                case RivetingActionStage.ValidCandidate:
                    return ProcessHolding(observation, coreHole);

                default:
                    Reset();
                    return BuildResult("状态已复位");
            }
        }

        /// <summary>
        /// 清空当前动作状态，回到等待枪嘴进入ROI的初始状态。
        /// </summary>
        public void Reset()
        {
            _stage = RivetingActionStage.Idle;
            _currentHole = null;
            _hasOuterEntered = false;
            _isValidCandidate = false;
            _lostFrames = 0;
            _holdingFrames.Clear();
            _enterTime = DateTime.MinValue;
            _holdStartTime = DateTime.MinValue;
            _holdQualifiedTime = DateTime.MinValue;
            _gunStartTime = DateTime.MinValue;
            _gunStopTime = DateTime.MinValue;
            _hasGunStartSignal = false;
            _hasGunStopSignal = false;
        }

        /// <summary>
        /// 处理空闲阶段，等待枪嘴进入外围ROI或核心ROI。
        /// </summary>
        private RivetingActionJudgeResult ProcessIdle(NozzleFrameObservation observation, HoleRoiDefinition outerHole, HoleRoiDefinition coreHole)
        {
            if (outerHole != null)
            {
                _stage = RivetingActionStage.Approaching;
                _currentHole = outerHole;
                _hasOuterEntered = true;
                _enterTime = observation.Timestamp;
                _lostFrames = 0;
                return BuildResult("枪嘴进入外围ROI，开始靠近孔位");
            }

            if (!_config.RequireOuterBeforeCore && coreHole != null)
            {
                StartHolding(observation, coreHole);
                return BuildResult("枪嘴进入核心ROI，开始停留判定");
            }

            return BuildResult("等待枪嘴进入孔位外围ROI");
        }

        /// <summary>
        /// 处理靠近阶段，确认枪嘴是否从外围ROI进入对应核心ROI。
        /// </summary>
        private RivetingActionJudgeResult ProcessApproaching(NozzleFrameObservation observation, HoleRoiDefinition outerHole, HoleRoiDefinition coreHole)
        {
            if (_currentHole == null)
            {
                Reset();
                return BuildResult("当前孔位为空，已复位");
            }

            if (coreHole != null && coreHole.HoleId == _currentHole.HoleId)
            {
                StartHolding(observation, coreHole);
                return BuildResult("枪嘴进入核心ROI，开始停留判定");
            }

            if (outerHole != null && outerHole.HoleId == _currentHole.HoleId)
            {
                _lostFrames = 0;
                return BuildResult("枪嘴在外围ROI内靠近");
            }

            _lostFrames++;
            if (_lostFrames > _config.MaxLostFrames)
            {
                Reset();
                return BuildResult("靠近过程中离开外围ROI，动作取消");
            }

            return BuildResult("靠近过程中短暂丢失，等待恢复");
        }

        /// <summary>
        /// 处理核心ROI停留阶段，校验角度、指向、稳定性和停留时间。
        /// </summary>
        private RivetingActionJudgeResult ProcessHolding(NozzleFrameObservation observation, HoleRoiDefinition coreHole)
        {
            if (_currentHole == null)
            {
                Reset();
                return BuildResult("当前孔位为空，已复位");
            }

            if (coreHole != null && coreHole.HoleId == _currentHole.HoleId)
            {
                var angleOk = IsAngleInRange(observation.GunAngleDegrees, _currentHole.MinAngleDegrees, _currentHole.MaxAngleDegrees);
                var pointingOk = IsPointingToHole(observation, _currentHole);

                if (angleOk && pointingOk)
                {
                    _lostFrames = 0;
                    AddHoldingFrame(observation);
                    UpdateGunSignalState(observation);

                    var holdMilliseconds = (int)(observation.Timestamp - _holdStartTime).TotalMilliseconds;
                    var stable = IsHoldingStable();
                    var gunSignalOk = IsGunSignalSatisfied();

                    if (holdMilliseconds >= _currentHole.MinStayMilliseconds && stable && gunSignalOk)
                    {
                        _isValidCandidate = true;
                        _holdQualifiedTime = _holdQualifiedTime == DateTime.MinValue ? observation.Timestamp : _holdQualifiedTime;
                        _stage = RivetingActionStage.ValidCandidate;

                        if (!_config.CompleteOnLeaveCoreRoi)
                        {
                            var completed = BuildCompletedEvent(observation.Timestamp, true, "动作已满足停留要求");
                            Reset();
                            return new RivetingActionJudgeResult
                            {
                                Stage = RivetingActionStage.Completed,
                                CurrentHoleId = completed.HoleId,
                                HoldMilliseconds = completed.HoldMilliseconds,
                                IsInCoreRoi = true,
                                IsInOuterRoi = true,
                                IsAngleOk = true,
                                IsPointingOk = true,
                                IsStable = stable,
                                IsGunSignalOk = gunSignalOk,
                                Message = completed.Message,
                                CompletedEvent = completed
                            };
                        }

                        return BuildResult("停留时间满足，等待离开核心ROI确认完成");
                    }

                    if (!stable)
                    {
                        return BuildResult("核心ROI内抖动过大");
                    }

                    return BuildResult(_config.RequireGunStartStopSignal && !gunSignalOk
                        ? "核心ROI内停留中，等待拉铆枪启动/停止信号"
                        : "核心ROI内停留中");
                }

                return ProcessHoldingInvalidFrame(observation.Timestamp, angleOk ? "枪嘴指向孔位不满足" : "枪体角度不满足");
            }

            return ProcessLeaveCoreRoi(observation.Timestamp);
        }

        /// <summary>
        /// 处理无有效枪嘴观测的帧，并根据当前阶段决定容错或取消动作。
        /// </summary>
        private RivetingActionJudgeResult ProcessInvalidFrame(DateTime timestamp, string message)
        {
            if (_stage == RivetingActionStage.Holding || _stage == RivetingActionStage.ValidCandidate)
            {
                return ProcessHoldingInvalidFrame(timestamp, message);
            }

            if (_stage == RivetingActionStage.Approaching)
            {
                _lostFrames++;
                if (_lostFrames > _config.MaxLostFrames)
                {
                    Reset();
                    return BuildResult("靠近过程中目标丢失，动作取消");
                }
            }

            return BuildResult(message);
        }

        /// <summary>
        /// 处理停留阶段中角度、指向或检测结果暂时不满足的帧。
        /// </summary>
        private RivetingActionJudgeResult ProcessHoldingInvalidFrame(DateTime timestamp, string message)
        {
            _lostFrames++;
            if (_lostFrames <= _config.MaxLostFrames)
            {
                return BuildResult(message + "，短暂容错");
            }

            return ProcessLeaveCoreRoi(timestamp);
        }

        /// <summary>
        /// 处理枪嘴离开核心ROI时的动作完成或无效动作输出。
        /// </summary>
        private RivetingActionJudgeResult ProcessLeaveCoreRoi(DateTime timestamp)
        {
            if (_isValidCandidate)
            {
                var completed = BuildCompletedEvent(timestamp, true, "检测到一次视觉有效拉铆动作");
                Reset();
                return new RivetingActionJudgeResult
                {
                    Stage = RivetingActionStage.Completed,
                    CurrentHoleId = completed.HoleId,
                    HoldMilliseconds = completed.HoldMilliseconds,
                    IsAngleOk = true,
                    IsPointingOk = true,
                    IsStable = true,
                    Message = completed.Message,
                    CompletedEvent = completed
                };
            }

            var invalid = BuildCompletedEvent(timestamp, false, "离开核心ROI，但停留时间或稳定性不足，动作无效");
            Reset();
            return new RivetingActionJudgeResult
            {
                Stage = RivetingActionStage.Invalid,
                CurrentHoleId = invalid.HoleId,
                HoldMilliseconds = invalid.HoldMilliseconds,
                Message = invalid.Message,
                CompletedEvent = invalid
            };
        }

        /// <summary>
        /// 进入核心ROI停留阶段，并记录停留开始时间和当前孔位。
        /// </summary>
        private void StartHolding(NozzleFrameObservation observation, HoleRoiDefinition hole)
        {
            _stage = RivetingActionStage.Holding;
            _currentHole = hole;
            _enterTime = _enterTime == DateTime.MinValue ? observation.Timestamp : _enterTime;
            _holdStartTime = observation.Timestamp;
            _holdQualifiedTime = DateTime.MinValue;
            _gunStartTime = DateTime.MinValue;
            _gunStopTime = DateTime.MinValue;
            _isValidCandidate = false;
            _hasGunStartSignal = false;
            _hasGunStopSignal = false;
            _lostFrames = 0;
            _holdingFrames.Clear();
            AddHoldingFrame(observation);
        }

        /// <summary>
        /// 记录核心ROI停留阶段内检测到的拉铆枪启动和停止信号。
        /// </summary>
        private void UpdateGunSignalState(NozzleFrameObservation observation)
        {
            if (observation == null || !observation.IsGunSignalAvailable)
            {
                return;
            }

            if (observation.GunStartSignal && !_hasGunStartSignal)
            {
                _hasGunStartSignal = true;
                _gunStartTime = observation.Timestamp;
            }

            if (observation.GunStopSignal && _hasGunStartSignal && !_hasGunStopSignal)
            {
                _hasGunStopSignal = true;
                _gunStopTime = observation.Timestamp;
            }
        }

        /// <summary>
        /// 判断工具启停信号是否满足当前动作有效性要求。
        /// </summary>
        private bool IsGunSignalSatisfied()
        {
            return !_config.RequireGunStartStopSignal || (_hasGunStartSignal && _hasGunStopSignal);
        }

        /// <summary>
        /// 缓存停留阶段的最近观测帧，用于计算位置和角度稳定性。
        /// </summary>
        private void AddHoldingFrame(NozzleFrameObservation observation)
        {
            _holdingFrames.Enqueue(observation);
            while (_holdingFrames.Count > 10)
            {
                _holdingFrames.Dequeue();
            }
        }

        /// <summary>
        /// 根据当前状态构建一次完成或无效的拉铆动作事件。
        /// </summary>
        private RivetingActionEvent BuildCompletedEvent(DateTime endTime, bool isValid, string message)
        {
            var holdMilliseconds = _holdStartTime == DateTime.MinValue ? 0 : (int)(endTime - _holdStartTime).TotalMilliseconds;
            return new RivetingActionEvent
            {
                HoleId = _currentHole == null ? string.Empty : _currentHole.HoleId,
                StepNo = _currentHole == null ? 0 : _currentHole.StepNo,
                StartTime = _enterTime == DateTime.MinValue ? _holdStartTime : _enterTime,
                HoldQualifiedTime = _holdQualifiedTime,
                GunStartTime = _gunStartTime,
                GunStopTime = _gunStopTime,
                EndTime = endTime,
                HoldMilliseconds = holdMilliseconds,
                IsValid = isValid,
                Message = message
            };
        }

        /// <summary>
        /// 构建当前帧的动作阶段结果，供界面实时显示。
        /// </summary>
        private RivetingActionJudgeResult BuildResult(string message)
        {
            var now = DateTime.Now;
            var holdMilliseconds = _holdStartTime == DateTime.MinValue ? 0 : (int)(now - _holdStartTime).TotalMilliseconds;
            return new RivetingActionJudgeResult
            {
                Stage = _stage,
                CurrentHoleId = _currentHole == null ? string.Empty : _currentHole.HoleId,
                HoldMilliseconds = holdMilliseconds,
                IsInCoreRoi = _stage == RivetingActionStage.Holding || _stage == RivetingActionStage.ValidCandidate,
                IsInOuterRoi = _hasOuterEntered,
                IsAngleOk = true,
                IsPointingOk = true,
                IsStable = IsHoldingStable(),
                IsGunSignalOk = IsGunSignalSatisfied(),
                Message = message
            };
        }

        /// <summary>
        /// 查找包含指定枪嘴点的外围ROI孔位。
        /// </summary>
        private HoleRoiDefinition FindOuterHole(PointF point)
        {
            return _holes.FirstOrDefault(item => item.ContainsOuter(point));
        }

        /// <summary>
        /// 查找包含指定枪嘴点的核心ROI孔位。
        /// </summary>
        private HoleRoiDefinition FindCoreHole(PointF point)
        {
            return _holes.FirstOrDefault(item => item.ContainsCore(point));
        }

        /// <summary>
        /// 判断角度是否位于允许范围内，支持跨越0度的角度区间。
        /// </summary>
        private bool IsAngleInRange(double angle, double min, double max)
        {
            var normalizedAngle = NormalizeAngle(angle);
            var normalizedMin = NormalizeAngle(min);
            var normalizedMax = NormalizeAngle(max);

            if (normalizedMin <= normalizedMax)
            {
                return normalizedAngle >= normalizedMin && normalizedAngle <= normalizedMax;
            }

            return normalizedAngle >= normalizedMin || normalizedAngle <= normalizedMax;
        }

        /// <summary>
        /// 判断枪体方向是否大致指向当前孔位中心。
        /// </summary>
        private bool IsPointingToHole(NozzleFrameObservation observation, HoleRoiDefinition hole)
        {
            if (_config.MaxPointingErrorDegrees >= 180)
            {
                return true;
            }

            var center = hole.Center;
            var dx = center.X - observation.NozzleCenter.X;
            var dy = center.Y - observation.NozzleCenter.Y;
            if (Math.Abs(dx) < 0.0001 && Math.Abs(dy) < 0.0001)
            {
                return true;
            }

            var targetAngle = NormalizeAngle(Math.Atan2(dy, dx) * 180.0 / Math.PI);
            var gunAngle = NormalizeAngle(observation.GunAngleDegrees);
            var diff = AngleDifference(gunAngle, targetAngle);
            return diff <= _config.MaxPointingErrorDegrees;
        }

        /// <summary>
        /// 判断停留阶段内枪嘴位置和枪体角度是否足够稳定。
        /// </summary>
        private bool IsHoldingStable()
        {
            if (_holdingFrames.Count <= 2)
            {
                return true;
            }

            var points = _holdingFrames.Select(item => item.NozzleCenter).ToList();
            var avgX = points.Average(item => item.X);
            var avgY = points.Average(item => item.Y);
            var maxDistance = points.Max(item => Distance(item, new PointF((float)avgX, (float)avgY)));

            var angles = _holdingFrames.Select(item => item.GunAngleDegrees).ToList();
            var maxAngleDiff = 0.0;
            for (var i = 0; i < angles.Count; i++)
            {
                for (var j = i + 1; j < angles.Count; j++)
                {
                    maxAngleDiff = Math.Max(maxAngleDiff, AngleDifference(angles[i], angles[j]));
                }
            }

            return maxDistance <= _config.MaxPositionJitterPixels && maxAngleDiff <= _config.MaxAngleJitterDegrees;
        }

        /// <summary>
        /// 计算两个图像点之间的欧氏距离。
        /// </summary>
        private double Distance(PointF a, PointF b)
        {
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// 将角度归一化到0到360度范围。
        /// </summary>
        private double NormalizeAngle(double angle)
        {
            var normalized = angle % 360.0;
            if (normalized < 0)
            {
                normalized += 360.0;
            }

            return normalized;
        }

        /// <summary>
        /// 计算两个角度之间的最小夹角。
        /// </summary>
        private double AngleDifference(double a, double b)
        {
            var diff = Math.Abs(NormalizeAngle(a) - NormalizeAngle(b));
            return diff > 180 ? 360 - diff : diff;
        }
    }
}
