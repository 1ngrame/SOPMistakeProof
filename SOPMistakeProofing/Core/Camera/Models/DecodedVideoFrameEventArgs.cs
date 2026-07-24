using System;

namespace SOPMistakeProofing.Core.Camera.Models
{
    /// <summary>
    /// 表示从 PlayCtrl 解码回调中抽取的一帧独立 YV12 图像。
    /// </summary>
    public sealed class DecodedVideoFrameEventArgs : EventArgs
    {
        /// <summary>
        /// 保存抽样帧数据、尺寸和采集时间，数据缓冲区归事件接收方只读使用。
        /// </summary>
        public DecodedVideoFrameEventArgs(byte[] yv12Data, int width, int height, DateTime timestamp)
        {
            Yv12Data = yv12Data;
            Width = width;
            Height = height;
            Timestamp = timestamp;
        }

        public byte[] Yv12Data { get; private set; }

        public int Width { get; private set; }

        public int Height { get; private set; }

        public DateTime Timestamp { get; private set; }
    }
}
