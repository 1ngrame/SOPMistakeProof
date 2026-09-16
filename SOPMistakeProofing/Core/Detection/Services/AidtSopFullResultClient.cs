using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Aidt.Sop.Integration
{
    /// <summary>
    /// 读取单个本机AIDT SOP设备汇合器返回的完整原始JSON；设备A和设备B必须分别创建实例。
    /// </summary>
    public sealed class AidtSopFullResultClient : IDisposable
    {
        private readonly HttpClient _http;

        /// <summary>
        /// 使用仅限本机回环地址的结果服务创建客户端，防止把56001/56002直接暴露到网络。
        /// </summary>
        public AidtSopFullResultClient(string resultUrl, TimeSpan? timeout = null)
        {
            Uri baseAddress;
            if (!Uri.TryCreate((resultUrl ?? string.Empty).TrimEnd('/') + "/", UriKind.Absolute, out baseAddress)
                || !string.Equals(baseAddress.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || !(string.Equals(baseAddress.Host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(baseAddress.Host, "localhost", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("AIDT结果地址必须是本机HTTP回环地址。", nameof(resultUrl));
            }

            _http = new HttpClient
            {
                BaseAddress = baseAddress,
                Timeout = timeout ?? TimeSpan.FromSeconds(3)
            };
        }

        /// <summary>返回当前完整结果服务的本机基础地址，供连接状态诊断使用。</summary>
        public string ResultUrl => _http.BaseAddress?.ToString().TrimEnd('/') ?? string.Empty;

        /// <summary>返回GET /health的完整UTF-8 JSON正文。</summary>
        public Task<string> GetHealthJsonAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            return GetJsonAsync("health", cancellationToken);
        }

        /// <summary>返回GET /state的完整UTF-8 JSON正文。</summary>
        public Task<string> GetStateJsonAsync(CancellationToken cancellationToken = default(CancellationToken))
        {
            return GetJsonAsync("state", cancellationToken);
        }

        /// <summary>返回指定游标之后GET /results的完整UTF-8 JSON正文。</summary>
        public Task<string> GetResultsJsonAsync(
            long after,
            int limit = 50,
            CancellationToken cancellationToken = default(CancellationToken))
        {
            return GetJsonAsync(
                string.Format("results?after={0}&limit={1}", Math.Max(0, after), Math.Max(1, Math.Min(100, limit))),
                cancellationToken);
        }

        /// <summary>
        /// 先产生完整快照，再持续产生完整状态变化；服务重启或游标过期时自动重新同步快照。
        /// </summary>
        public async IAsyncEnumerable<SopRawResultUpdate> WatchAsync(
            TimeSpan? pollInterval = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default(CancellationToken))
        {
            var interval = pollInterval ?? TimeSpan.FromMilliseconds(100);
            var snapshot = await ReadSnapshotAsync(cancellationToken).ConfigureAwait(false);
            var bootId = snapshot.FeedBootId;
            var cursor = snapshot.Cursor;
            yield return snapshot;

            while (!cancellationToken.IsCancellationRequested)
            {
                var pageJson = await GetResultsJsonAsync(cursor, 50, cancellationToken).ConfigureAwait(false);
                using (var pageDocument = JsonDocument.Parse(pageJson))
                {
                    var page = RequireObject(pageDocument.RootElement, "GET /results");
                    var pageBootId = ReadRequiredString(page, "feed_boot_id");
                    var truncated = ReadBoolean(page, "truncated");

                    if ((!string.IsNullOrWhiteSpace(bootId)
                         && !string.Equals(pageBootId, bootId, StringComparison.Ordinal))
                        || truncated)
                    {
                        snapshot = await ReadSnapshotAsync(cancellationToken).ConfigureAwait(false);
                        bootId = snapshot.FeedBootId;
                        cursor = snapshot.Cursor;
                        yield return snapshot;
                        continue;
                    }

                    bootId = pageBootId;
                    var emitted = false;
                    JsonElement results;
                    if (page.TryGetProperty("results", out results)
                        && results.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in results.EnumerateArray())
                        {
                            var itemObject = RequireObject(item, "results[]");
                            var itemCursor = ReadInt64(itemObject, "cursor");
                            var state = RequirePropertyObject(itemObject, "result");
                            cursor = Math.Max(cursor, itemCursor);
                            emitted = true;
                            yield return new SopRawResultUpdate(
                                false,
                                bootId,
                                cursor,
                                state.GetRawText(),
                                pageJson);
                        }
                    }

                    cursor = Math.Max(cursor, ReadInt64(page, "cursor"));
                    if (!emitted)
                    {
                        await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
                    }
                }
            }
        }

        /// <summary>释放内部HTTP连接资源。</summary>
        public void Dispose()
        {
            _http.Dispose();
        }

        /// <summary>读取并拆分/state外层信封和完整state对象。</summary>
        private async Task<SopRawResultUpdate> ReadSnapshotAsync(CancellationToken cancellationToken)
        {
            var responseJson = await GetStateJsonAsync(cancellationToken).ConfigureAwait(false);
            using (var document = JsonDocument.Parse(responseJson))
            {
                var envelope = RequireObject(document.RootElement, "GET /state");
                var state = RequirePropertyObject(envelope, "state");
                return new SopRawResultUpdate(
                    true,
                    ReadRequiredString(envelope, "feed_boot_id"),
                    ReadRequiredInt64(envelope, "latest_cursor"),
                    state.GetRawText(),
                    responseJson);
            }
        }

        /// <summary>请求本机结果服务并返回未经裁剪的JSON正文。</summary>
        private async Task<string> GetJsonAsync(string path, CancellationToken cancellationToken)
        {
            try
            {
                using (var response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false))
                {
                    var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            string.Format("AIDT结果接口请求失败：{0} {1}", (int)response.StatusCode, content),
                            null,
                            response.StatusCode);
                    }
                    if (string.IsNullOrWhiteSpace(content))
                    {
                        throw new InvalidDataException("AIDT结果接口返回空数据：" + path);
                    }
                    return content;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new HttpRequestException(
                    string.Format("AIDT完整结果请求异常：GET {0}/{1}", ResultUrl, path),
                    exception);
            }
        }

        /// <summary>校验指定JSON节点为对象并原样返回。</summary>
        private static JsonElement RequireObject(JsonElement value, string label)
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException(label + "不是JSON对象。");
            }
            return value;
        }

        /// <summary>读取必需的对象类型属性，缺失时抛出可诊断异常。</summary>
        private static JsonElement RequirePropertyObject(JsonElement value, string propertyName)
        {
            JsonElement property;
            if (!value.TryGetProperty(propertyName, out property)
                || property.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("接口返回缺少对象字段：" + propertyName);
            }
            return property;
        }

        /// <summary>读取可选字符串属性，缺失时返回空字符串。</summary>
        private static string ReadString(JsonElement value, string propertyName)
        {
            JsonElement property;
            return value.TryGetProperty(propertyName, out property)
                   && property.ValueKind == JsonValueKind.String
                ? property.GetString() ?? string.Empty
                : string.Empty;
        }

        /// <summary>读取必需字符串属性，防止把旧版无启动标识响应持久化为空值。</summary>
        private static string ReadRequiredString(JsonElement value, string propertyName)
        {
            var result = ReadString(value, propertyName);
            if (string.IsNullOrWhiteSpace(result))
            {
                throw new InvalidDataException("接口返回缺少必需字符串字段：" + propertyName);
            }
            return result;
        }

        /// <summary>读取可选Int64属性，缺失或格式错误时返回0。</summary>
        private static long ReadInt64(JsonElement value, string propertyName)
        {
            JsonElement property;
            long parsed;
            return value.TryGetProperty(propertyName, out property)
                   && property.TryGetInt64(out parsed)
                ? parsed
                : 0L;
        }

        /// <summary>读取必需Int64属性，允许游标值为0但不允许字段缺失。</summary>
        private static long ReadRequiredInt64(JsonElement value, string propertyName)
        {
            JsonElement property;
            long parsed;
            if (!value.TryGetProperty(propertyName, out property)
                || !property.TryGetInt64(out parsed))
            {
                throw new InvalidDataException("接口返回缺少必需整数值字段：" + propertyName);
            }
            return parsed;
        }

        /// <summary>读取可选布尔属性，缺失时返回false。</summary>
        private static bool ReadBoolean(JsonElement value, string propertyName)
        {
            JsonElement property;
            return value.TryGetProperty(propertyName, out property)
                   && (property.ValueKind == JsonValueKind.True || property.ValueKind == JsonValueKind.False)
                   && property.GetBoolean();
        }
    }

    /// <summary>保存一次完整AIDT设备状态以及承载它的启动标识和游标。</summary>
    public sealed class SopRawResultUpdate
    {
        /// <summary>创建一次完整快照或增量结果中的完整状态对象。</summary>
        public SopRawResultUpdate(
            bool isSnapshot,
            string feedBootId,
            long cursor,
            string stateJson,
            string responseJson)
        {
            IsSnapshot = isSnapshot;
            FeedBootId = feedBootId ?? string.Empty;
            Cursor = cursor;
            StateJson = stateJson ?? string.Empty;
            ResponseJson = responseJson ?? string.Empty;
        }

        public bool IsSnapshot { get; private set; }

        public string FeedBootId { get; private set; }

        public long Cursor { get; private set; }

        public string StateJson { get; private set; }

        public string ResponseJson { get; private set; }
    }
}
