using Aidt.Sop.Integration;
using SOPMistakeProofing.Core.Detection.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 分别监听设备A和设备B的本机完整SOP结果，并独立持久化各自的启动标识和游标。
    /// </summary>
    public sealed class AidtSopResultMonitor : IDisposable
    {
        private readonly string _checkpointDirectory;
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();
        private readonly Dictionary<string, AidtSopFullResultClient> _clients
            = new Dictionary<string, AidtSopFullResultClient>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Task> _monitorTasks = new List<Task>();
        private bool _started;

        public event EventHandler<AidtSopBusinessStateEventArgs> StateChanged;

        public event EventHandler<AidtSopMonitorErrorEventArgs> MonitorFailed;

        /// <summary>使用应用本地状态目录创建双设备结果监听器。</summary>
        public AidtSopResultMonitor(string checkpointDirectory)
        {
            if (string.IsNullOrWhiteSpace(checkpointDirectory))
            {
                throw new ArgumentException("AIDT游标持久化目录不能为空。", nameof(checkpointDirectory));
            }
            _checkpointDirectory = checkpointDirectory;
        }

        /// <summary>
        /// 为设备A和设备B启动独立任务；每个任务先读取/state完整快照，再进入WatchAsync。
        /// </summary>
        public void Start()
        {
            if (_started)
            {
                return;
            }

            Directory.CreateDirectory(_checkpointDirectory);
            _clients["device_a"] = new AidtSopFullResultClient("http://127.0.0.1:56001");
            _clients["device_b"] = new AidtSopFullResultClient("http://127.0.0.1:56002");
            foreach (var pair in _clients)
            {
                _monitorTasks.Add(Task.Run(
                    () => MonitorDeviceAsync(pair.Key, pair.Value, _cancellation.Token),
                    _cancellation.Token));
            }
            _started = true;
        }

        /// <summary>取消两个设备的监听并等待后台任务正常退出。</summary>
        public async Task StopAsync()
        {
            if (!_started)
            {
                return;
            }

            _cancellation.Cancel();
            try
            {
                await Task.WhenAll(_monitorTasks.ToArray()).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 窗口关闭触发的取消属于正常退出，不记录为AIDT故障。
            }
            _started = false;
        }

        /// <summary>取消监听并释放两个本机HTTP客户端。</summary>
        public void Dispose()
        {
            _cancellation.Cancel();
            try
            {
                Task.WaitAll(_monitorTasks.ToArray(), 2000);
            }
            catch (AggregateException exception)
            {
                var unexpected = exception.Flatten().InnerExceptions
                    .FirstOrDefault(item => !(item is OperationCanceledException));
                if (unexpected != null)
                {
                    RaiseMonitorFailed("shutdown", string.Empty, 1, false, unexpected);
                }
            }
            foreach (var client in _clients.Values)
            {
                client.Dispose();
            }
            _clients.Clear();
            _cancellation.Dispose();
        }

        /// <summary>持续监控一个设备，网络异常时有限延时后从完整快照重新开始。</summary>
        private async Task MonitorDeviceAsync(
            string expectedDeviceId,
            AidtSopFullResultClient client,
            CancellationToken cancellationToken)
        {
            var consecutiveFailureCount = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var initial = await ReadInitialSnapshotAsync(client, cancellationToken).ConfigureAwait(false);
                    ValidateDeviceId(expectedDeviceId, initial);
                    await PublishAsync(initial, cancellationToken).ConfigureAwait(false);
                    consecutiveFailureCount = 0;
                    if (string.IsNullOrWhiteSpace(initial.FeedBootId))
                    {
                        await MonitorLegacySnapshotsAsync(
                            expectedDeviceId,
                            client,
                            initial.RawStateJson,
                            cancellationToken).ConfigureAwait(false);
                        continue;
                    }
                    var lastBootId = initial.FeedBootId;
                    var lastCursor = initial.Cursor;

                    await foreach (var update in client.WatchAsync(cancellationToken: cancellationToken)
                        .ConfigureAwait(false))
                    {
                        if (string.Equals(update.FeedBootId, lastBootId, StringComparison.Ordinal)
                            && update.Cursor == lastCursor)
                        {
                            continue;
                        }

                        var state = AidtSopBusinessState.Parse(
                            update.FeedBootId,
                            update.Cursor,
                            update.IsSnapshot,
                            update.StateJson);
                        ValidateDeviceId(expectedDeviceId, state);
                        await PublishAsync(state, cancellationToken).ConfigureAwait(false);
                        consecutiveFailureCount = 0;
                        lastBootId = state.FeedBootId;
                        lastCursor = state.Cursor;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    consecutiveFailureCount++;
                    var healthAvailable = await IsHealthAvailableAsync(client, cancellationToken).ConfigureAwait(false);
                    RaiseMonitorFailed(
                        expectedDeviceId,
                        client.ResultUrl,
                        consecutiveFailureCount,
                        healthAvailable,
                        exception);
                    await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
                }
            }
        }

        /// <summary>监听失败后独立请求健康接口，区分瞬时结果异常和服务真实离线。</summary>
        private static async Task<bool> IsHealthAvailableAsync(
            AidtSopFullResultClient client,
            CancellationToken cancellationToken)
        {
            try
            {
                await client.GetHealthJsonAsync(cancellationToken).ConfigureAwait(false);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 兼容缺少feed_boot_id的旧版汇合器：只轮询完整快照，不伪造或持久化启动标识和游标。
        /// </summary>
        private async Task MonitorLegacySnapshotsAsync(
            string expectedDeviceId,
            AidtSopFullResultClient client,
            string initialStateJson,
            CancellationToken cancellationToken)
        {
            var lastStateJson = initialStateJson ?? string.Empty;
            while (!cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), cancellationToken).ConfigureAwait(false);
                var state = await ReadInitialSnapshotAsync(client, cancellationToken).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(state.FeedBootId))
                {
                    return;
                }
                ValidateDeviceId(expectedDeviceId, state);
                if (string.Equals(lastStateJson, state.RawStateJson, StringComparison.Ordinal))
                {
                    continue;
                }
                await PublishAsync(state, cancellationToken).ConfigureAwait(false);
                lastStateJson = state.RawStateJson;
            }
        }

        /// <summary>显式调用/state并解析外层feed_boot_id、latest_cursor和完整state对象。</summary>
        private static async Task<AidtSopBusinessState> ReadInitialSnapshotAsync(
            AidtSopFullResultClient client,
            CancellationToken cancellationToken)
        {
            var responseJson = await client.GetStateJsonAsync(cancellationToken).ConfigureAwait(false);
            using (var document = JsonDocument.Parse(responseJson))
            {
                var envelope = document.RootElement;
                JsonElement state;
                if (envelope.ValueKind != JsonValueKind.Object
                    || !envelope.TryGetProperty("state", out state)
                    || state.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("AIDT /state响应缺少完整state对象。");
                }

                return AidtSopBusinessState.Parse(
                    ReadString(envelope, "feed_boot_id"),
                    ReadInt64(envelope, "latest_cursor"),
                    true,
                    state.GetRawText());
            }
        }

        /// <summary>持久化设备游标后再发布业务状态，确保界面状态有对应恢复记录。</summary>
        private async Task PublishAsync(
            AidtSopBusinessState state,
            CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(state.FeedBootId))
            {
                await SaveCheckpointAsync(state, cancellationToken).ConfigureAwait(false);
            }
            var handler = StateChanged;
            if (handler != null)
            {
                handler(this, new AidtSopBusinessStateEventArgs(state));
            }
        }

        /// <summary>将每个设备的feed_boot_id和cursor写入独立JSON文件。</summary>
        private async Task SaveCheckpointAsync(
            AidtSopBusinessState state,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(state.FeedBootId))
            {
                throw new InvalidDataException("AIDT未返回feed_boot_id，拒绝持久化无效设备游标。");
            }
            var checkpoint = new AidtSopCursorCheckpoint
            {
                DeviceId = state.DeviceId,
                FeedBootId = state.FeedBootId,
                Cursor = state.Cursor,
                UpdatedAtUtc = DateTime.UtcNow
            };
            var json = JsonSerializer.Serialize(checkpoint, new JsonSerializerOptions { WriteIndented = true });
            var filePath = Path.Combine(_checkpointDirectory, state.DeviceId + "_cursor.json");
            await File.WriteAllTextAsync(filePath, json, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>校验56001和56002没有返回到错误的设备编号。</summary>
        private static void ValidateDeviceId(string expectedDeviceId, AidtSopBusinessState state)
        {
            if (!string.Equals(expectedDeviceId, state.DeviceId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(string.Format(
                    "AIDT结果设备不匹配：期望{0}，实际{1}。",
                    expectedDeviceId,
                    string.IsNullOrWhiteSpace(state.DeviceId) ? "(空)" : state.DeviceId));
            }
        }

        /// <summary>向上层发布单个设备的监听异常。</summary>
        private void RaiseMonitorFailed(
            string deviceId,
            string resultUrl,
            int consecutiveFailureCount,
            bool healthAvailable,
            Exception exception)
        {
            var handler = MonitorFailed;
            if (handler != null)
            {
                handler(this, new AidtSopMonitorErrorEventArgs(
                    deviceId,
                    resultUrl,
                    consecutiveFailureCount,
                    healthAvailable,
                    exception));
            }
        }

        /// <summary>读取可选字符串属性。</summary>
        private static string ReadString(JsonElement value, string propertyName)
        {
            JsonElement property;
            return value.TryGetProperty(propertyName, out property)
                   && property.ValueKind == JsonValueKind.String
                ? property.GetString() ?? string.Empty
                : string.Empty;
        }

        /// <summary>读取必需字符串属性，旧版无信封接口会在此给出明确兼容性错误。</summary>
        private static string ReadRequiredString(JsonElement value, string propertyName)
        {
            var result = ReadString(value, propertyName);
            if (string.IsNullOrWhiteSpace(result))
            {
                throw new InvalidDataException("AIDT /state缺少必需字段：" + propertyName);
            }
            return result;
        }

        /// <summary>读取可选Int64属性。</summary>
        private static long ReadInt64(JsonElement value, string propertyName)
        {
            JsonElement property;
            long parsed;
            return value.TryGetProperty(propertyName, out property)
                   && property.TryGetInt64(out parsed)
                ? parsed
                : 0L;
        }

        /// <summary>读取必需Int64属性，游标可以为0但字段必须存在。</summary>
        private static long ReadRequiredInt64(JsonElement value, string propertyName)
        {
            JsonElement property;
            long parsed;
            if (!value.TryGetProperty(propertyName, out property)
                || !property.TryGetInt64(out parsed))
            {
                throw new InvalidDataException("AIDT /state缺少必需字段：" + propertyName);
            }
            return parsed;
        }
    }

    /// <summary>把一份设备业务状态包装为标准事件参数。</summary>
    public sealed class AidtSopBusinessStateEventArgs : EventArgs
    {
        /// <summary>创建完整结果状态变化事件。</summary>
        public AidtSopBusinessStateEventArgs(AidtSopBusinessState state)
        {
            State = state;
        }

        public AidtSopBusinessState State { get; private set; }
    }

    /// <summary>把设备监听异常包装为标准事件参数。</summary>
    public sealed class AidtSopMonitorErrorEventArgs : EventArgs
    {
        /// <summary>创建包含设备编号和异常的监听失败事件。</summary>
        public AidtSopMonitorErrorEventArgs(
            string deviceId,
            string resultUrl,
            int consecutiveFailureCount,
            bool healthAvailable,
            Exception exception)
        {
            DeviceId = deviceId ?? string.Empty;
            ResultUrl = resultUrl ?? string.Empty;
            ConsecutiveFailureCount = Math.Max(1, consecutiveFailureCount);
            HealthAvailable = healthAvailable;
            Exception = exception;
        }

        public string DeviceId { get; private set; }

        public string ResultUrl { get; private set; }

        public int ConsecutiveFailureCount { get; private set; }

        public bool HealthAvailable { get; private set; }

        public Exception Exception { get; private set; }
    }

    /// <summary>持久化一个设备最后处理到的汇合器启动标识和游标。</summary>
    public sealed class AidtSopCursorCheckpoint
    {
        public string DeviceId { get; set; } = string.Empty;

        public string FeedBootId { get; set; } = string.Empty;

        public long Cursor { get; set; }

        public DateTime UpdatedAtUtc { get; set; }
    }
}
