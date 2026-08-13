using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Core.Detection.Models;
using DetectionHoleRoi = SOPMistakeProofing.Core.Detection.Models.HoleRoiDefinition;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 按配置孔位生成确定性的虚拟枪头轨迹，用于无真实模型时验证离线检测流程。
    /// </summary>
    public sealed class VirtualRivetingModel
    {
        private readonly List<DetectionHoleRoi> _holes;
        private readonly RivetingActionDetector _actionDetector;
        private int _holeIndex;
        private int _phase;

        /// <summary>从当前SOP配置创建虚拟模型和正式动作判定器。</summary>
        public VirtualRivetingModel(IEnumerable<SopActionItem> actions)
        {
            var config = new RivetingActionJudgeConfig
            {
                RequireGunStartStopSignal = false,
                RequireOuterBeforeCore = true,
                CompleteOnLeaveCoreRoi = true
            };
            _holes = SopDetectionFactory.BuildDetectionHoleRois(actions, 1.8F)
                .OrderBy(item => item.StepNo)
                .ToList();
            _actionDetector = new RivetingActionDetector(_holes, config);
        }

        public bool HasConfiguredHoles { get { return _holes.Count > 0; } }

        public bool IsCompleted { get { return _holeIndex >= _holes.Count; } }

        /// <summary>重置虚拟轨迹，使离线测试从第一个孔位重新开始。</summary>
        public void Reset()
        {
            _holeIndex = 0;
            _phase = 0;
            _actionDetector.Reset();
        }

        /// <summary>用一帧视频时间推进虚拟检测轨迹，并返回正式动作判定结果和显示框。</summary>
        public VirtualRivetingFrameResult ProcessFrame(DateTime timestamp)
        {
            if (IsCompleted)
            {
                return new VirtualRivetingFrameResult(
                    _actionDetector.ProcessFrame(new NozzleFrameObservation { Timestamp = timestamp, IsDetected = false }),
                    null);
            }

            var hole = _holes[_holeIndex];
            NozzleFrameObservation observation;
            YoloDetectionBox detection = null;
            if (_phase == 0)
            {
                var approachPoint = BuildApproachPoint(hole);
                observation = BuildObservation(hole, approachPoint, timestamp);
                detection = BuildDetectionBox(hole, approachPoint);
                _phase = 1;
            }
            else if (_phase == 1)
            {
                observation = BuildObservation(hole, hole.Center, timestamp);
                detection = BuildDetectionBox(hole, hole.Center);
            }
            else
            {
                observation = new NozzleFrameObservation { Timestamp = timestamp, IsDetected = false };
            }

            var judgeResult = _actionDetector.ProcessFrame(observation);
            if (_phase == 1 && judgeResult.Stage == RivetingActionStage.ValidCandidate)
            {
                _phase = 2;
            }
            if (judgeResult.CompletedEvent != null)
            {
                _holeIndex++;
                _phase = 0;
            }
            return new VirtualRivetingFrameResult(judgeResult, detection);
        }

        /// <summary>生成位于外圈ROI内且尽量避开核心ROI的靠近点。</summary>
        private static PointF BuildApproachPoint(DetectionHoleRoi hole)
        {
            var y = hole.Center.Y;
            var rightPoint = new PointF((hole.CoreRoi.Right + hole.OuterRoi.Right) / 2F, y);
            if (hole.OuterRoi.Contains(rightPoint) && !hole.CoreRoi.Contains(rightPoint))
            {
                return rightPoint;
            }
            return new PointF((hole.OuterRoi.Left + hole.CoreRoi.Left) / 2F, y);
        }

        /// <summary>按孔位允许角度构造高置信度虚拟枪头观测。</summary>
        private static NozzleFrameObservation BuildObservation(DetectionHoleRoi hole, PointF point, DateTime timestamp)
        {
            return new NozzleFrameObservation
            {
                Timestamp = timestamp,
                IsDetected = true,
                NozzleCenter = point,
                GunAngleDegrees = BuildAllowedAngle(hole.MinAngleDegrees, hole.MaxAngleDegrees),
                Confidence = 0.95D,
                IsGunSignalAvailable = false
            };
        }

        /// <summary>计算允许角度区间的中间值，并兼容跨越零度的配置。</summary>
        private static double BuildAllowedAngle(double minimum, double maximum)
        {
            var min = NormalizeAngle(minimum);
            var max = NormalizeAngle(maximum);
            var span = max >= min ? max - min : max + 360D - min;
            return NormalizeAngle(min + span / 2D);
        }

        /// <summary>把角度归一化到0至360度。</summary>
        private static double NormalizeAngle(double angle)
        {
            var normalized = angle % 360D;
            return normalized < 0D ? normalized + 360D : normalized;
        }

        /// <summary>在虚拟枪头中心附近生成用于视频叠加显示的目标框。</summary>
        private static YoloDetectionBox BuildDetectionBox(DetectionHoleRoi hole, PointF point)
        {
            const float boxSize = 48F;
            return new YoloDetectionBox(
                -1,
                "VIRTUAL " + hole.HoleId,
                0.95F,
                new RectangleF(point.X - boxSize / 2F, point.Y - boxSize / 2F, boxSize, boxSize));
        }
    }

    /// <summary>保存一帧虚拟模型输出的动作判定结果和视频叠加框。</summary>
    public sealed class VirtualRivetingFrameResult
    {
        /// <summary>创建单帧虚拟检测结果。</summary>
        public VirtualRivetingFrameResult(RivetingActionJudgeResult judgeResult, YoloDetectionBox detection)
        {
            JudgeResult = judgeResult;
            Detection = detection;
        }

        public RivetingActionJudgeResult JudgeResult { get; private set; }

        public YoloDetectionBox Detection { get; private set; }
    }
}
