using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 表示视频画面中一个映射孔位的业务显示状态。
    /// </summary>
    public enum SopHoleOverlayState
    {
        Pending = 0,
        Current = 1,
        Completed = 2,
        Abnormal = 3
    }

    /// <summary>
    /// 保存一个孔位在原始视频坐标系中的轮廓及其SOP显示状态。
    /// </summary>
    public sealed class SopHoleOverlayItem
    {
        public string HoleId { get; set; } = string.Empty;

        public IReadOnlyList<PointF> Polygon { get; set; } = new List<PointF>();

        public SopHoleOverlayState State { get; set; }

        public bool Highlighted { get; set; }

        /// <summary>
        /// 创建线程安全绘制所需的独立孔位轮廓副本。
        /// </summary>
        public SopHoleOverlayItem Clone()
        {
            return new SopHoleOverlayItem
            {
                HoleId = HoleId,
                Polygon = (Polygon ?? new List<PointF>()).ToList(),
                State = State,
                Highlighted = Highlighted
            };
        }
    }
}
