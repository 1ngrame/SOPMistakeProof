using System;
using System.Collections.Generic;
using SOPMistakeProofing.Core.Camera.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用request_id短时保存AIDT发图所对应的原始YV12帧，供完整SOP结果精确关联原图。
    /// </summary>
    public sealed class AidtFrameCorrelationStore
    {
        private readonly object _syncRoot = new object();
        private readonly Dictionary<string, AidtOriginalFrameReference> _frames
            = new Dictionary<string, AidtOriginalFrameReference>(StringComparer.Ordinal);
        private readonly Queue<string> _requestOrder = new Queue<string>();
        private readonly int _capacity;

        /// <summary>创建固定容量的原图关联缓存，避免连续视频长期占用内存。</summary>
        public AidtFrameCorrelationStore(int capacity = 16)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }
            _capacity = capacity;
        }

        /// <summary>保存一次成功发图的相机编号、request_id和对应原始帧引用。</summary>
        public void Track(string cameraId, string requestId, DecodedVideoFrameEventArgs frame)
        {
            if (string.IsNullOrWhiteSpace(cameraId)
                || string.IsNullOrWhiteSpace(requestId)
                || frame == null)
            {
                return;
            }

            lock (_syncRoot)
            {
                if (!_frames.ContainsKey(requestId))
                {
                    _requestOrder.Enqueue(requestId);
                }
                _frames[requestId] = new AidtOriginalFrameReference(cameraId, requestId, frame);
                while (_requestOrder.Count > _capacity)
                {
                    var expired = _requestOrder.Dequeue();
                    _frames.Remove(expired);
                }
            }
        }

        /// <summary>按AIDT完整结果返回的request_id查找对应原始帧。</summary>
        public bool TryGet(string requestId, out AidtOriginalFrameReference frameReference)
        {
            lock (_syncRoot)
            {
                return _frames.TryGetValue(requestId ?? string.Empty, out frameReference);
            }
        }

        /// <summary>清空停止检测或切换项目之前缓存的原图关联。</summary>
        public void Clear()
        {
            lock (_syncRoot)
            {
                _frames.Clear();
                _requestOrder.Clear();
            }
        }
    }

    /// <summary>保存一个request_id关联的相机编号和原始视频帧。</summary>
    public sealed class AidtOriginalFrameReference
    {
        /// <summary>创建只读原图关联记录。</summary>
        public AidtOriginalFrameReference(
            string cameraId,
            string requestId,
            DecodedVideoFrameEventArgs frame)
        {
            CameraId = cameraId ?? string.Empty;
            RequestId = requestId ?? string.Empty;
            Frame = frame;
        }

        public string CameraId { get; private set; }

        public string RequestId { get; private set; }

        public DecodedVideoFrameEventArgs Frame { get; private set; }
    }
}
