using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;

namespace SOPMistakeProofing.Core.Algorithm.Models
{
    public class NotchInspInput
    {
        // 相机ID（0=Upper，1=Lower）
        public int CamID { get; set; }

        // 图像ID，用于标识当前送检图像
        public string ImageID { get; set; }

        // 检测图像数据，固定为8bpp灰度图
        public Bitmap Bmp { get; set; }

    }

    public class NotchInspOutput
    {
        // 晶圆ID
        [JsonProperty("WaferId")]
        public string WaferId { get; set; }

        // 位置ID，默认值为1
        [JsonProperty("PosNo")]
        public int PosNo { get; set; } = 1;

        // 图像ID/图像序号，单图场景默认值为1
        [JsonProperty("ImgNo")]
        public int ImgNo { get; set; } = 1;

        // 缺陷数量
        [JsonProperty("DefectNum")]
        public int DefectNum { get; set; }

        // 检测到的目标框列表
        [JsonProperty("obj_box")]
        public List<NotchDefectBox> ObjBox { get; set; } = new List<NotchDefectBox>();
    }

    public class NotchDefectBox
    {
        // 目标框左上角X坐标
        [JsonProperty("locationX")]
        public int LocationX { get; set; }

        // 目标框左上角Y坐标
        [JsonProperty("locationY")]
        public int LocationY { get; set; }

        // 目标框宽度
        [JsonProperty("SizeX")]
        public int SizeX { get; set; }

        // 目标框高度
        [JsonProperty("SizeY")]
        public int SizeY { get; set; }

        // 目标框右下角X坐标
        [JsonProperty("x2")]
        public int X2 { get; set; }

        // 目标框右下角Y坐标
        [JsonProperty("y2")]
        public int Y2 { get; set; }

        // 目标框置信度
        [JsonProperty("conf")]
        public double Conf { get; set; }

        // 便于界面绘制的矩形区域，不参与JSON序列化/反序列化
        [JsonIgnore]
        public Rectangle Rect => new Rectangle(LocationX, LocationY, SizeX, SizeY);
    }
}
