using System.Drawing;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 拉铆孔位ROI定义。
    /// CoreRoi 用于有效动作判定，OuterRoi 用于靠近过程判定。
    /// </summary>
    public class HoleRoiDefinition
    {
        public string HoleId { get; set; }

        public int StepNo { get; set; }

        public string DisplayName { get; set; }

        public RectangleF CoreRoi { get; set; }

        public RectangleF OuterRoi { get; set; }

        public double MinAngleDegrees { get; set; }

        public double MaxAngleDegrees { get; set; }

        public int MinStayMilliseconds { get; set; }

        public int MaxStayMilliseconds { get; set; }

        public bool Enabled { get; set; }

        public PointF Center
        {
            get
            {
                return new PointF(CoreRoi.Left + CoreRoi.Width / 2f, CoreRoi.Top + CoreRoi.Height / 2f);
            }
        }

        public HoleRoiDefinition()
        {
            HoleId = string.Empty;
            DisplayName = string.Empty;
            MinAngleDegrees = 60;
            MaxAngleDegrees = 120;
            MinStayMilliseconds = 800;
            MaxStayMilliseconds = 5000;
            Enabled = true;
        }

        public bool ContainsCore(PointF point)
        {
            return Enabled && CoreRoi.Contains(point);
        }

        public bool ContainsOuter(PointF point)
        {
            return Enabled && OuterRoi.Contains(point);
        }
    }
}
