using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Core.Camera.Models;

namespace SOPMistakeProofing.Core.Camera.Services
{
    /// <summary>
    /// 为单台相机保存短时循环帧缓存，供枪信号触发后提取前后证据帧。
    /// </summary>
    public sealed class CameraFrameRingBuffer
    {
        private readonly object _syncRoot = new object();
        private readonly LinkedList<DecodedVideoFrameEventArgs> _frames = new LinkedList<DecodedVideoFrameEventArgs>();
        private readonly TimeSpan _retention;
        private readonly int _maximumFrames;

        /// <summary>
        /// 创建指定保留时长和最大帧数的循环缓存。
        /// </summary>
        public CameraFrameRingBuffer(TimeSpan retention, int maximumFrames)
        {
            _retention = retention <= TimeSpan.Zero ? TimeSpan.FromSeconds(2) : retention;
            _maximumFrames = Math.Max(8, maximumFrames);
        }

        /// <summary>
        /// 添加最新解码帧，并删除超过时长或容量限制的旧帧。
        /// </summary>
        public void Add(DecodedVideoFrameEventArgs frame)
        {
            if (frame == null)
            {
                return;
            }

            lock (_syncRoot)
            {
                _frames.AddLast(frame);
                var oldestAllowed = frame.Timestamp - _retention;
                while (_frames.Count > 0
                       && (_frames.First.Value.Timestamp < oldestAllowed || _frames.Count > _maximumFrames))
                {
                    _frames.RemoveFirst();
                }
            }
        }

        /// <summary>
        /// 返回触发时间前后指定范围内的帧，并按与触发时间的距离排序。
        /// </summary>
        public IReadOnlyList<DecodedVideoFrameEventArgs> GetWindow(
            DateTime triggerTimestamp,
            TimeSpan before,
            TimeSpan after,
            int maximumResultFrames)
        {
            var start = triggerTimestamp - before;
            var end = triggerTimestamp + after;
            lock (_syncRoot)
            {
                return _frames
                    .Where(frame => frame.Timestamp >= start && frame.Timestamp <= end)
                    .OrderBy(frame => Math.Abs((frame.Timestamp - triggerTimestamp).Ticks))
                    .Take(Math.Max(1, maximumResultFrames))
                    .OrderBy(frame => frame.Timestamp)
                    .ToList();
            }
        }

        /// <summary>
        /// 清空当前相机的全部缓存帧。
        /// </summary>
        public void Clear()
        {
            lock (_syncRoot)
            {
                _frames.Clear();
            }
        }
    }
}
