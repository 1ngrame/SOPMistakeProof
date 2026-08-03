using System.Drawing;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 将标准参考图中的孔位ROI按当前工件平移量转换到实时画面。
    /// </summary>
    public static class DynamicRoiTransformer
    {
        /// <summary>
        /// 返回应用二维平移后的ROI，不修改项目中保存的标准ROI。
        /// </summary>
        public static RectangleF Translate(HoleRoiDefinition roi, float offsetX, float offsetY)
        {
            return roi == null
                ? RectangleF.Empty
                : new RectangleF(roi.X + offsetX, roi.Y + offsetY, roi.Width, roi.Height);
        }
    }
}
