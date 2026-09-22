using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HslCommunication.Profinet.Siemens;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Plc
{
    /// <summary>窗口专用的双PLC只读轮询，独立连接避免占用生产判定通讯锁。</summary>
    public sealed class PlcIoMonitorService : IDisposable
    {
        private sealed class Channel
        {
            public readonly object SyncRoot = new object();
            public PlcVariables Configuration;
            public string Key;
            public PlcIoMonitorSnapshot Snapshot;
        }

        private readonly Channel[] _channels = { new Channel(), new Channel() };
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly Task[] _workers;
        private int _disposed;

        /// <summary>创建两条独立后台通道；收到启用配置前不会连接PLC。</summary>
        public PlcIoMonitorService()
        {
            _workers = new[] { Task.Run(() => PollAsync(0)), Task.Run(() => PollAsync(1)) };
        }

        /// <summary>仅在连接参数或Bool地址变化时替换配置并清除旧读数。</summary>
        public void UpdateConfiguration(PlcVariables plc1, PlcVariables plc2)
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            UpdateChannel(0, plc1 ?? new PlcVariables());
            UpdateChannel(1, plc2 ?? new PlcVariables());
        }

        /// <summary>返回线程安全快照，超时未更新时隐藏旧True/False，防止残留绿色。</summary>
        public PlcIoMonitorSnapshot GetSnapshot(int plcIndex)
        {
            if (plcIndex < 1 || plcIndex > 2) throw new ArgumentOutOfRangeException(nameof(plcIndex));
            var channel = _channels[plcIndex - 1];
            lock (channel.SyncRoot)
            {
                var snapshot = channel.Snapshot;
                if (snapshot == null) return null;
                var expiry = DateTime.UtcNow.AddMilliseconds(-Math.Max(1000L, 3L * snapshot.PollIntervalMilliseconds));
                if (!snapshot.Signals.Any(signal => signal.Value.HasValue && (signal.SampledAt ?? snapshot.SampledAt) < expiry)) return snapshot;
                return new PlcIoMonitorSnapshot
                {
                    Name = snapshot.Name, IpAddress = snapshot.IpAddress,
                    PollIntervalMilliseconds = snapshot.PollIntervalMilliseconds,
                    SampledAt = snapshot.SampledAt, Status = "数据过期，等待通讯恢复",
                    Signals = Array.AsReadOnly(snapshot.Signals.Select(signal =>
                        signal.Value.HasValue && (signal.SampledAt ?? snapshot.SampledAt) < expiry
                            ? Unknown(signal, "数据过期") : signal).ToArray())
                };
            }
        }

        /// <summary>复制新配置并立即发布等待状态，项目切换后不显示旧项目的值。</summary>
        private void UpdateChannel(int index, PlcVariables variables)
        {
            var definitions = DefineSignals(variables);
            var key = string.Join("\n", new[]
            {
                variables.Enabled.ToString(), variables.IpAddress, variables.Port.ToString(),
                variables.Rack.ToString(), variables.Slot.ToString(), variables.ConnectTimeoutMilliseconds.ToString(),
                variables.PollIntervalMilliseconds.ToString()
            }.Concat(definitions.Select(signal => signal.Address)));
            var channel = _channels[index];
            lock (channel.SyncRoot)
            {
                if (channel.Key == key) return;
                channel.Key = key;
                channel.Configuration = variables.Clone();
                var status = !variables.Enabled ? "未启用" : string.IsNullOrWhiteSpace(variables.IpAddress) ? "IP未配置" : "等待读取";
                channel.Snapshot = CreateSnapshot(index, variables, status, null,
                    definitions.Select(signal => Unknown(signal, status)).ToArray());
            }
        }

        /// <summary>按现有参数表列出全部Bool输入、输出及预留位，数值结果寄存器不混入Bool监控。</summary>
        private static PlcIoSignalSnapshot[] DefineSignals(PlcVariables variables)
        {
            return new[]
            {
                new PlcIoSignalSnapshot { Address = variables.StartWorkAddress, Meaning = "输入 · 整件开始" },
                new PlcIoSignalSnapshot { Address = variables.EndWorkAddress, Meaning = "输入 · 整件结束" },
                new PlcIoSignalSnapshot { Address = variables.GunStateAddress, Meaning = "输入 · 枪1状态（False开始 / True完成）" },
                new PlcIoSignalSnapshot { Address = variables.Gun2StateAddress, Meaning = "输入 · 枪2状态（False开始 / True完成）" },
                new PlcIoSignalSnapshot { Address = variables.Gun3StateAddress, Meaning = "输入 · 枪3状态（False开始 / True完成）" },
                new PlcIoSignalSnapshot { Address = variables.ResultValidAddress, Meaning = "输出回读 · 结果有效" },
                new PlcIoSignalSnapshot { Address = variables.VisionReadyAddress, Meaning = "输出回读 · 视觉就绪" },
                new PlcIoSignalSnapshot { Address = variables.ReservedSignal1Address, Meaning = "预留布尔信号1" },
                new PlcIoSignalSnapshot { Address = variables.ReservedSignal2Address, Meaning = "预留布尔信号2" }
            };
        }

        /// <summary>构造未知卡片；空地址明确显示未配置。</summary>
        private static PlcIoSignalSnapshot Unknown(PlcIoSignalSnapshot signal, string reason)
        {
            return new PlcIoSignalSnapshot
            {
                Address = signal.Address, Meaning = signal.Meaning,
                Error = string.IsNullOrWhiteSpace(signal.Address) ? "未配置" : reason
            };
        }

        /// <summary>构造整轮快照，只有完成采样后才记录UTC时间。</summary>
        private static PlcIoMonitorSnapshot CreateSnapshot(int index, PlcVariables variables, string status,
            DateTime? sampledAt, PlcIoSignalSnapshot[] signals)
        {
            return new PlcIoMonitorSnapshot
            {
                Name = "PLC" + (index + 1), IpAddress = variables.IpAddress,
                PollIntervalMilliseconds = Math.Max(50, variables.PollIntervalMilliseconds),
                Status = status, SampledAt = sampledAt, Signals = Array.AsReadOnly(signals)
            };
        }

        /// <summary>独立轮询一套PLC；配置变更时关闭旧连接，失败地址不影响其它卡片读取。</summary>
        private async Task PollAsync(int index)
        {
            var channel = _channels[index];
            SiemensS7Net client = null;
            PlcVariables connectedConfiguration = null;
            try
            {
                while (!_stop.IsCancellationRequested)
                {
                    PlcVariables configuration;
                    lock (channel.SyncRoot) configuration = channel.Configuration;
                    if (!ReferenceEquals(configuration, connectedConfiguration))
                    {
                        client?.ConnectClose();
                        client = null;
                        connectedConfiguration = configuration;
                    }
                    if (configuration == null || !configuration.Enabled || string.IsNullOrWhiteSpace(configuration.IpAddress))
                    {
                        await Task.Delay(100, _stop.Token).ConfigureAwait(false);
                        continue;
                    }

                    var elapsed = Stopwatch.StartNew();
                    var definitions = DefineSignals(configuration);
                    PlcIoMonitorSnapshot snapshot;
                    try
                    {
                        if (client == null)
                        {
                            client = new SiemensS7Net(SiemensPLCS.S1500, configuration.IpAddress.Trim())
                            {
                                Port = configuration.Port <= 0 ? 102 : configuration.Port,
                                Rack = configuration.Rack, Slot = configuration.Slot,
                                ConnectTimeOut = Math.Max(500, configuration.ConnectTimeoutMilliseconds),
                                ReceiveTimeOut = Math.Max(500, configuration.ConnectTimeoutMilliseconds)
                            };
                            var connection = client.ConnectServer();
                            if (!connection.IsSuccess) throw new InvalidOperationException(connection.Message);
                        }
                        var signals = new PlcIoSignalSnapshot[definitions.Length];
                        var superseded = false;
                        for (var i = 0; i < definitions.Length; i++)
                        {
                            _stop.Token.ThrowIfCancellationRequested();
                            lock (channel.SyncRoot) superseded = !ReferenceEquals(channel.Configuration, configuration);
                            if (superseded) break;
                            var definition = definitions[i];
                            if (string.IsNullOrWhiteSpace(definition.Address))
                            {
                                signals[i] = Unknown(definition, "未配置");
                                continue;
                            }
                            try
                            {
                                var result = client.ReadBool(definition.Address.Trim());
                                signals[i] = result.IsSuccess
                                    ? new PlcIoSignalSnapshot { Address = definition.Address, Meaning = definition.Meaning, Value = result.Content, SampledAt = DateTime.UtcNow }
                                    : Unknown(definition, "读取失败：" + result.Message);
                            }
                            catch (Exception exception) when (!(exception is OperationCanceledException))
                            {
                                signals[i] = Unknown(definition, "读取失败：" + exception.Message);
                            }
                        }
                        if (superseded) continue;
                        var failed = signals.Any(signal => !string.IsNullOrWhiteSpace(signal.Address) && !signal.Value.HasValue);
                        snapshot = CreateSnapshot(index, configuration, failed ? "部分地址读取失败" : "监控中（只读）", DateTime.UtcNow, signals);
                        if (failed) { client.ConnectClose(); client = null; }
                    }
                    catch (Exception exception) when (!(exception is OperationCanceledException))
                    {
                        snapshot = CreateSnapshot(index, configuration, "连接失败：" + exception.Message, null,
                            definitions.Select(signal => Unknown(signal, "连接失败")).ToArray());
                        client?.ConnectClose();
                        client = null;
                    }
                    lock (channel.SyncRoot)
                    {
                        if (ReferenceEquals(channel.Configuration, configuration) && !_stop.IsCancellationRequested)
                            channel.Snapshot = snapshot;
                    }
                    // 按每轮起点计算间隔，慢读取时不叠加排队；分段等待让参数变化及时生效。
                    var interval = Math.Max(50, configuration.PollIntervalMilliseconds);
                    do
                    {
                        await Task.Delay((int)Math.Max(1, Math.Min(100, interval - elapsed.ElapsedMilliseconds)), _stop.Token).ConfigureAwait(false);
                        lock (channel.SyncRoot)
                            if (!ReferenceEquals(channel.Configuration, configuration)) break;
                    } while (elapsed.ElapsedMilliseconds < interval);
                }
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            finally { client?.ConnectClose(); }
        }

        /// <summary>停止后台轮询且不阻塞窗体关闭；进行中的网络读取超时后释放连接。</summary>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _stop.Cancel();
            _ = Task.WhenAll(_workers).ContinueWith(completed => { _ = completed.Exception; _stop.Dispose(); }, TaskScheduler.Default);
        }
    }
}
