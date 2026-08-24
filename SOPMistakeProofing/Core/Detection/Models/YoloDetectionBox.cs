using System.Drawing;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 表示映射到原始视频帧坐标系的一次 YOLO 检测结果。
    /// </summary>
    public sealed class YoloDetectionBox
    {
        /// <summary>
        /// 保存类别、置信度和原始帧坐标框，供实时叠加绘制使用。
        /// </summary>
        public YoloDetectionBox(
            int classId,
            string label,
            float confidence,
            RectangleF bounds,
            PointF? keypoint = null,
            float keypointConfidence = 0F)
        {
            ClassId = classId;
            Label = label;
            Confidence = confidence;
            Bounds = bounds;
            Keypoint = keypoint;
            KeypointConfidence = keypointConfidence;
        }

        public int ClassId { get; private set; }

        public string Label { get; private set; }

        public float Confidence { get; private set; }

        public RectangleF Bounds { get; private set; }

        public PointF? Keypoint { get; private set; }

        public float KeypointConfidence { get; private set; }
    }
}
