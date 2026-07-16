using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SOPMistakeProofing.Core.Camera.Models
{
    public class DalsaModel
    {
        /// <summary>
        /// 采集卡配置文件路径
        /// </summary>
        public string CcfPath { get; set; }

        /// <summary>
        /// 采集卡名称，若插入多个卡，需区分不同卡的名称，通常以_1、_2等后缀区分
        /// </summary>
        public string CardName { get; set; }

        /// <summary>
        /// 相机名，对于非dalsa相机，该项可设置为空；对于dalsa相机，该名称可在相机专家软件上查看。
        /// </summary>
        public string CameraName { get; set; } = "";

        /// <summary>
        /// 采集卡索引，若插入多个卡，需区分不同卡的索引，通常以0、1等区分
        /// </summary>
        public int CardFlowIndex { get; set; } = 0;

        /// <summary>
        /// 相机索引，同一张卡插入多个相机时，需区分不同相机的索引，通常以0、1等区分；一张卡插入一个相机，则该项设置为0。
        /// </summary>
        public int CameraFlowIndex { get; set; } = 0;

        /// <summary>
        /// 相机类型，CameraLink或者HS
        /// </summary>
        public string CameraType { get; set; }


        
    }
}
