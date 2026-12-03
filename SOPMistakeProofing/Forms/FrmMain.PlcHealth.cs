using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private readonly long[] _heartbeatFrameTicks = new long[5];
        private readonly int[] _heartbeatInferenceFaults = new int[5];
        private static readonly HttpClient HeartbeatHttp = new HttpClient { Timeout = TimeSpan.FromMilliseconds(700) };

        /// <summary>独立于工件周期每秒检查健康；网络检查不占用PLC通信锁。</summary>
        private void StartPlcHealthMonitoring(PlcConnectionRuntime runtime)
        {
            var generation = Interlocked.Increment(ref runtime.HealthGeneration);
            runtime.LastHealthMessage = null;
            runtime.HealthTimer = new Timer(async _ => await PublishPlcHealthAsync(runtime, generation), null, 0, 1000);
        }

        /// <summary>注销定时任务并在关闭旧连接前尽力清零；代号隔离旧任务，防止下线后重新写True。</summary>
        private void StopPlcHealthMonitoring(PlcConnectionRuntime runtime)
        {
            Interlocked.Increment(ref runtime.HealthGeneration);
            runtime.HealthTimer?.Dispose();
            runtime.HealthTimer = null;
            lock (runtime.SyncRoot)
            {
                runtime.CommunicationStopped = true;
                if (runtime.Client == null || runtime.Variables == null || !runtime.Variables.Enabled) return;
                foreach (var address in new[] { runtime.Variables.HeartbeatAddress, runtime.Variables.SoftwareOnlineAddress })
                {
                    if (string.IsNullOrWhiteSpace(address)) continue;
                    try
                    {
                        var result = runtime.Client.Write(address.Trim(), false);
                        if (!result.IsSuccess) throw new InvalidOperationException(result.Message);
                    }
                    catch (Exception ex)
                    {
                        AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "软件下线清零失败：" + address + "，" + ex.Message);
                    }
                }
            }
        }

        /// <summary>并行探测所属双相机的Runtime；异常暂停心跳写入，在线位独立于检测健康，日志只记录状态变化。</summary>
        private async Task PublishPlcHealthAsync(PlcConnectionRuntime runtime, int generation)
        {
            if (Interlocked.Exchange(ref runtime.HealthBusy, 1) != 0) return;
            try
            {
                var errors = await Task.WhenAll(runtime.CameraIndexes.Select(CheckHeartbeatCameraAsync));
                var reason = string.Join("；", errors.Where(error => !string.IsNullOrEmpty(error)));
                lock (runtime.SyncRoot)
                {
                    if (generation != runtime.HealthGeneration || runtime.CommunicationStopped || runtime.Client == null) return;
                    if (!EnsurePlcConnected(runtime)) return;
                    WriteHealthFlag(runtime, runtime.Variables.SoftwareOnlineAddress, true);
                    PublishHeartbeat(runtime, reason.Length == 0);
                    var message = reason.Length == 0 ? "视觉心跳恢复正常。" : "视觉心跳报警：" + reason;
                    if (runtime.LastHealthMessage != message)
                    {
                        runtime.LastHealthMessage = message;
                        AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + message);
                    }
                }
            }
            catch (Exception ex)
            {
                lock (runtime.SyncRoot)
                {
                    if (generation != runtime.HealthGeneration || runtime.CommunicationStopped) return;
                    runtime.Connected = false;
                    runtime.Client?.ConnectClose();
                    ReportPlcError(runtime, "心跳/在线写入失败：" + ex.Message);
                }
            }
            finally { Interlocked.Exchange(ref runtime.HealthBusy, 0); }
        }

        /// <summary>同时要求新鲜解码帧、成功的Runtime健康响应及无未恢复推理错误；不以工件空闲作为异常。</summary>
        private async Task<string> CheckHeartbeatCameraAsync(int cameraIndex)
        {
            try
            {
                var json = await HeartbeatHttp.GetStringAsync("http://127.0.0.1:" + (50052 + cameraIndex * 1000) + "/health");
                var ticks = Interlocked.Read(ref _heartbeatFrameTicks[cameraIndex]);
                var streaming = _multiCameraPreviews.TryGetValue(cameraIndex, out var preview) && preview.IsPreviewing;
                return EvaluateHeartbeatHealth(cameraIndex, json, streaming, ticks,
                    DateTime.UtcNow.Ticks, Volatile.Read(ref _heartbeatInferenceFaults[cameraIndex]) != 0);
            }
            catch (Exception ex) { return "CAM" + cameraIndex + " AIDT健康检查失败：" + ex.Message; }
        }

        /// <summary>集中健康判据，缺失健康字段按异常处理，支持不依赖现场设备的边界验证。</summary>
        private static string EvaluateHeartbeatHealth(int cameraIndex, string json, bool streaming,
            long frameTicks, long nowTicks, bool inferenceFault)
        {
            using (var document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True
                    || (root.TryGetProperty("health", out var health) && health.GetString() != "healthy"))
                    return "CAM" + cameraIndex + " AIDT未就绪";
            }
            if (!streaming || frameTicks == 0 || nowTicks - frameTicks > TimeSpan.FromSeconds(3).Ticks)
                return "CAM" + cameraIndex + "未取流或超过3秒无解码帧";
            if (inferenceFault) return "CAM" + cameraIndex + "推理异常，等待成功推理恢复";
            return string.Empty;
        }

        /// <summary>健康时翻转心跳，异常时保留PLC原值；仅在写入成功后推进状态，恢复时继续交替。</summary>
        private static void PublishHeartbeat(PlcConnectionRuntime runtime, bool healthy)
        {
            if (!healthy || string.IsNullOrWhiteSpace(runtime.Variables.HeartbeatAddress)) return;
            var nextValue = !runtime.LastHeartbeatValue;
            WriteHealthFlag(runtime, runtime.Variables.HeartbeatAddress, nextValue);
            runtime.LastHeartbeatValue = nextValue;
        }

        /// <summary>每次都实际写Bool；空地址跳过以允许现场禁用单个输出。</summary>
        private static void WriteHealthFlag(PlcConnectionRuntime runtime, string address, bool value)
        {
            if (string.IsNullOrWhiteSpace(address)) return;
            var result = runtime.Client.Write(address.Trim(), value);
            if (!result.IsSuccess) throw new InvalidOperationException(address + "：" + result.Message);
        }
    }
}
