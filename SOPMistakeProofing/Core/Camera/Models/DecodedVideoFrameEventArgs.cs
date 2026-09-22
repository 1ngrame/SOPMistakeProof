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
            : this(yv12Data, width, height, timestamp, 0, 0, 0, string.Empty)
        {
        }

        /// <summary>在原有帧数据之外保留视频流帧标识和单调时钟，供视觉回放关联。</summary>
        public DecodedVideoFrameEventArgs(byte[] yv12Data, int width, int height, DateTime timestamp,
            long streamTimestampMs, uint frameNumber, long clockTicks, string streamSessionId)
        {
            Yv12Data = yv12Data;
            Width = width;
            Height = height;
            Timestamp = timestamp;
            StreamTimestampMs = streamTimestampMs;
            FrameNumber = frameNumber;
            ClockTicks = clockTicks;
            StreamSessionId = streamSessionId;
        }

        public byte[] Yv12Data { get; private set; }

        public int Width { get; private set; }

        public int Height { get; private set; }

        public DateTime Timestamp { get; private set; }

        public long StreamTimestampMs { get; private set; }

        public uint FrameNumber { get; private set; }

        public long ClockTicks { get; private set; }

        public string StreamSessionId { get; private set; }

        // 仅在已开启保存的录像内绑定；结果队列不会保留本帧的像素缓冲区。
        internal SOPMistakeProofing.Core.Replay.ReplayCaptureSession ReplayCapture { get; set; }
    }
}
