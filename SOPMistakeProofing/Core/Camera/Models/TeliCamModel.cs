using SOPMistakeProofing.DAL;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace SOPMistakeProofing.Core.Camera.Models
{
    [TypeDescriptionProvider(typeof(OrderedTypeDescriptionProvider))]
    [CategoryOrder("设备信息", "图像采集")]
    public class TeliCamModel
    {
        [XmlAttribute]
        [ReadOnly(true)]
        [DisplayName("索引")]
        [Description("相机自定义索引名称，针对多相机情况")]
        [Category("设备信息")]
        [PropertyOrder(1)]
        public int CamIndex { get; set; } = 0;

        [XmlAttribute]
        [ReadOnly(true)]
        [DisplayName("名称")]
        [Description("相机的自定义名称")]
        [Category("设备信息")]
        [PropertyOrder(2)]
        public string Name { get; set; } = "CAM1";

        [XmlAttribute]
        [ReadOnly(true)]
        [DisplayName("名称")]
        [Description("相机序列号")]
        [Category("设备信息")]
        [PropertyOrder(3)]
        public string SerialNo { get; set; } = "000000";


        [DisplayName("曝光时间（us）")]
        [Description("相机传感器对光线的积分时间")]
        [Category("图像采集")]
        [PropertyOrder(1)]
        public double ExposureTime { get; set; } = 1000;


        [DisplayName("X方向像素尺寸")]
        [Description("相机传感器在X方向的像素尺寸，单位mm/pixel")]
        [Category("像素尺寸")]
        [PropertyOrder(1)]
        public double XPixelSize { get; set; } = 0.01;

        [DisplayName("Y方向像素尺寸")]
        [Description("相机传感器在Y方向的像素尺寸，单位mm/pixel")]
        [Category("像素尺寸")]
        [PropertyOrder(1)]
        public double YPixelSize { get; set; } = 0.01;
    }
}
