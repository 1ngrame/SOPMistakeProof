using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SOPMistakeProofing.Core.Camera.Models;

namespace SOPMistakeProofing.Core.Replay
{
    /// <summary>将录像期间送出的请求绑定到原会话，并在停止后限时收集在途结果。</summary>
    internal sealed class ReplayCaptureSession
    {
        internal static readonly string ClockSessionId = Guid.NewGuid().ToString("N");
        private readonly object _sync = new object();
        private readonly HashSet<CaptureRequest> _pending = new HashSet<CaptureRequest>();
        private readonly TaskCompletionSource<bool> _idle = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly ReplayRecordingSession _writer;
        private readonly long _startedClockTicks;
        private readonly string _streamSessionId;
        private bool _stopped;
        private Task _stopTask;
        internal Action<string> Warning { get; }

        /// <summary>启动仅保存标量和原始响应的后台文件会话，不保留像素缓冲区。</summary>
        internal ReplayCaptureSession(string videoPath, ReplayRecordingHeader header, Action<string> warning)
        {
            _startedClockTicks = header.StartedClockTicks;
            _streamSessionId = header.StreamSessionId;
            Warning = warning;
            _writer = new ReplayRecordingSession(videoPath, header, warning);
        }

        /// <summary>仅允许录像开始后且属于本视频流的帧进入会话，防止缓存帧跨录像串入。</summary>
        internal CaptureRequest BeginRequest(DecodedVideoFrameEventArgs frame)
        {
            lock (_sync)
            {
                if (_stopped || frame.ClockTicks < _startedClockTicks
                    || !string.Equals(frame.StreamSessionId, _streamSessionId, StringComparison.Ordinal))
                    return null;
                var request = new CaptureRequest(this, frame);
                _pending.Add(request);
                return request;
            }
        }

        /// <summary>停止接收新请求，最多等待五秒收集已送出的结果；重复调用复用同一任务。</summary>
        internal Task StopAsync(bool videoFinalized = true)
        {
            lock (_sync)
            {
                if (_stopTask != null) return _stopTask;
                _stopped = true;
                if (!videoFinalized) _writer.MarkIncomplete("录像封装失败，视频可能不完整。");
                if (_pending.Count == 0) _idle.TrySetResult(true);
                _stopTask = FinishAsync();
                return _stopTask;
            }
        }

        /// <summary>超时请求写成明确的缺失结果，再排空写入队列；不阻塞检测线程。</summary>
        private async Task FinishAsync()
        {
            if (await Task.WhenAny(_idle.Task, Task.Delay(TimeSpan.FromSeconds(5))).ConfigureAwait(false) != _idle.Task)
            {
                _writer.MarkIncomplete("录像结束后等待AIDT结果超时。");
                CaptureRequest[] pending;
                lock (_sync) pending = _pending.ToArray();
                foreach (var request in pending) request.Complete("error", "录像结束后五秒内未收到完整结果。");
            }
            await _idle.Task.ConfigureAwait(false);
            await _writer.CompleteAsync().ConfigureAwait(false);
        }

        /// <summary>提交一条标量结果，并释放在途计数，写入失败由记录器统一汇报。</summary>
        private void CompleteRequest(CaptureRequest request, ReplayResultRecord record)
        {
            // 先入队，再唤醒停止任务，保证footer不会抢在最后一条结果之前封口。
            _writer.TryWrite(record);
            lock (_sync)
            {
                _pending.Remove(request);
                if (_stopped && _pending.Count == 0) _idle.TrySetResult(true);
            }
        }

        /// <summary>保存一次送检请求的轻量快照，不引用原图，结果与异常只提交一次。</summary>
        internal sealed class CaptureRequest
        {
            private readonly ReplayCaptureSession _owner;
            private readonly string _streamSessionId;
            private readonly long _streamTimestampMs;
            private readonly uint _frameNumber;
            private readonly long _frameClockTicks;
            private readonly int _width;
            private readonly int _height;
            private readonly DateTime _requestStartedUtc;
            private readonly long _requestStartedClockTicks;
            private int _completed;
            internal string RequestId { get; set; } = string.Empty;
            internal string RawResponse { get; set; } = string.Empty;

            /// <summary>只复制帧标识和尺寸，确保后台慢写不会保留大图像。</summary>
            internal CaptureRequest(ReplayCaptureSession owner, DecodedVideoFrameEventArgs frame)
            {
                _owner = owner;
                _streamSessionId = frame.StreamSessionId;
                _streamTimestampMs = frame.StreamTimestampMs;
                _frameNumber = frame.FrameNumber;
                _frameClockTicks = frame.ClockTicks;
                _width = frame.Width;
                _height = frame.Height;
                _requestStartedUtc = DateTime.UtcNow;
                _requestStartedClockTicks = Stopwatch.GetTimestamp();
            }

            /// <summary>请求返回、解析异常或收尾超时均以同一个请求编号提交，不读取客户端历史结果。</summary>
            internal void Complete(string status, string error = null)
            {
                if (Interlocked.Exchange(ref _completed, 1) != 0) return;
                _owner.CompleteRequest(this, new ReplayResultRecord
                {
                    RequestId = RequestId,
                    StreamSessionId = _streamSessionId,
                    StreamTimestampMs = _streamTimestampMs,
                    FrameNumber = _frameNumber,
                    FrameClockTicks = _frameClockTicks,
                    Width = _width,
                    Height = _height,
                    RequestStartedUtc = _requestStartedUtc,
                    RequestStartedClockTicks = _requestStartedClockTicks,
                    ReceivedUtc = DateTime.UtcNow,
                    Status = status,
                    RawResponse = RawResponse,
                    Error = error
                });
            }
        }
    }
}
