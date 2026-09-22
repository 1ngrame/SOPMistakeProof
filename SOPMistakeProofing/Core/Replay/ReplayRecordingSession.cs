using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace SOPMistakeProofing.Core.Replay
{
    /// <summary>使用有界后台队列保存单路 AIDT 结果；写盘故障不向检测调用方传播。</summary>
    public sealed class ReplayRecordingSession
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        private readonly Channel<ReplayResultRecord> _queue;
        private readonly Action<string> _warning;
        private readonly object _admission = new object();
        private bool _closed;
        private long _accepted;
        private long _written;
        private long _overflow;
        private long _rejectedAfterClose;
        private int _overflowWarningSent;
        private string _failure;
        private string _incompleteReason;

        /// <summary>创建有界队列并启动后台写入；文件创建也在后台执行，避免阻塞检测线程。</summary>
        public ReplayRecordingSession(string videoPath, ReplayRecordingHeader header, Action<string> warning = null, int capacity = 512)
            : this(videoPath, header, warning, capacity, null)
        {
        }

        /// <summary>内部流工厂用于确定性验证慢盘和故障；生产使用不会覆盖旧数据的异步文件流。</summary>
        internal ReplayRecordingSession(string videoPath, ReplayRecordingHeader header, Action<string> warning, int capacity, Func<Stream> streamFactory)
        {
            SidecarPath = videoPath + ".aidt.jsonl";
            _warning = warning;
            _queue = Channel.CreateBounded<ReplayResultRecord>(new BoundedChannelOptions(Math.Max(1, capacity))
            {
                SingleReader = true,
                SingleWriter = false,
                FullMode = BoundedChannelFullMode.Wait,
                AllowSynchronousContinuations = false
            });
            Completion = Task.Run(() => WriteLoopAsync(header, streamFactory));
        }

        public string SidecarPath { get; }
        public Task Completion { get; }
        public long WrittenResults => Interlocked.Read(ref _written);
        public long DroppedResults => Interlocked.Read(ref _overflow) +
            (Failure == null ? 0 : Math.Max(0, Interlocked.Read(ref _accepted) - WrittenResults));
        public long RejectedAfterCloseResults => Interlocked.Read(ref _rejectedAfterClose);
        public string Failure => Volatile.Read(ref _failure);

        /// <summary>仅尝试将标量和原始响应引用入队；队列满立即返回并计数，不等待磁盘写入。</summary>
        public bool TryWrite(ReplayResultRecord result)
        {
            if (result == null)
                return false;
            lock (_admission)
            {
                if (_closed)
                {
                    Interlocked.Increment(ref _rejectedAfterClose);
                    return false;
                }
                if (_queue.Writer.TryWrite(result))
                {
                    Interlocked.Increment(ref _accepted);
                    return true;
                }
                Interlocked.Increment(ref _overflow);
                // 慢盘可能卡住写入循环，首次溢出另行后台告警，不等待磁盘恢复。
                if (Interlocked.CompareExchange(ref _overflowWarningSent, 1, 0) == 0)
                    _ = Task.Run(() => Warn("AIDT 回放记录队列已满，部分结果未保存；在线检测继续运行。"));
                return false;
            }
        }

        /// <summary>在封口前标记视频或请求关联不完整；原因合并到尾行而不干扰正常检测。</summary>
        public void MarkIncomplete(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return;
            lock (_admission)
            {
                if (_closed)
                    return;
                _incompleteReason = string.IsNullOrEmpty(_incompleteReason) ? reason : _incompleteReason + "; " + reason;
            }
        }

        /// <summary>幂等关闭入队并返回后台排空、刷新和封口任务，调用方可异步等待。</summary>
        public Task CompleteAsync()
        {
            lock (_admission)
            {
                _closed = true;
                _queue.Writer.TryComplete();
            }
            return Completion;
        }

        /// <summary>后台序列化并批量写入，每秒刷新；保存异常关闭记录并通过限量告警反馈。</summary>
        private async Task WriteLoopAsync(ReplayRecordingHeader header, Func<Stream> streamFactory)
        {
            try
            {
                using Stream stream = streamFactory == null
                    ? new FileStream(SidecarPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 65536, FileOptions.Asynchronous)
                    : streamFactory();
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 65536);
                await writer.WriteLineAsync(JsonSerializer.Serialize(header, JsonOptions)).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
                Task<bool> available = _queue.Reader.WaitToReadAsync().AsTask();
                Task flushTimer = Task.Delay(1000);
                while (true)
                {
                    await Task.WhenAny(available, flushTimer).ConfigureAwait(false);
                    if (available.IsCompleted)
                    {
                        if (!await available.ConfigureAwait(false))
                            break;
                        for (int count = 0; count < 64 && _queue.Reader.TryRead(out ReplayResultRecord result); count++)
                        {
                            await writer.WriteLineAsync(JsonSerializer.Serialize(result, JsonOptions)).ConfigureAwait(false);
                            Interlocked.Increment(ref _written);
                        }
                        available = _queue.Reader.WaitToReadAsync().AsTask();
                    }
                    if (flushTimer.IsCompleted)
                    {
                        await writer.FlushAsync().ConfigureAwait(false);
                        flushTimer = Task.Delay(1000);
                    }
                }
                long dropped = DroppedResults;
                string incomplete;
                lock (_admission) { incomplete = _incompleteReason; }
                if (dropped > 0)
                    incomplete = string.IsNullOrEmpty(incomplete) ? "queue_overflow" : incomplete + "; queue_overflow";
                var footer = new ReplayRecordingFooter
                {
                    EndedUtc = DateTime.UtcNow,
                    WrittenResults = WrittenResults,
                    DroppedResults = dropped,
                    Complete = string.IsNullOrEmpty(incomplete),
                    Error = incomplete
                };
                await writer.WriteLineAsync(JsonSerializer.Serialize(footer, JsonOptions)).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
                if (!footer.Complete)
                    Warn("AIDT 回放记录不完整，丢失 " + dropped + " 条结果：" + incomplete);
            }
            catch (Exception ex)
            {
                Volatile.Write(ref _failure, ex.Message);
                lock (_admission)
                {
                    _closed = true;
                    _queue.Writer.TryComplete();
                }
                while (_queue.Reader.TryRead(out _)) { }
                Warn("AIDT 回放记录保存失败，在线检测继续运行：" + ex.Message);
            }
        }

        /// <summary>在后台发出记录告警，并隔离告警接收方异常，防止反向影响检测或收尾任务。</summary>
        private void Warn(string message)
        {
            try { _warning?.Invoke(message); }
            catch (Exception ex) { Trace.TraceWarning("AIDT 回放告警回调失败：" + ex.Message); }
        }
    }
}
