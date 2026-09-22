using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SOPMistakeProofing.Core.Replay
{
    /// <summary>在后台等待记录封口后迁移配套文件，并为正常退出提供有界等待。</summary>
    internal static class ReplayFileCoordinator
    {
        private static readonly ConcurrentDictionary<string, Task> Closing = new ConcurrentDictionary<string, Task>(StringComparer.OrdinalIgnoreCase);
        private static readonly ConcurrentDictionary<long, Task> Tasks = new ConcurrentDictionary<long, Task>();
        private static readonly ConcurrentDictionary<string, Action<string>> Warnings = new ConcurrentDictionary<string, Action<string>>(StringComparer.OrdinalIgnoreCase);
        private static long _taskId;
        internal static Action<string> WarningSink { get; set; }

        /// <summary>注册收尾任务，完成后清理引用，避免长期生产累积任务对象。</summary>
        internal static void TrackClose(string videoPath, Task completion, Action<string> warning)
        {
            var path = Path.GetFullPath(videoPath);
            Closing[path] = completion;
            if (warning != null) Warnings[path] = warning;
            Track(ClearClosingAsync(path, completion));
        }

        /// <summary>等待写入结束后移除会话引用；并释放会话告警回调。</summary>
        private static async Task ClearClosingAsync(string path, Task completion)
        {
            try { await completion.ConfigureAwait(false); }
            finally
            {
                Closing.TryRemove(path, out _);
                Warnings.TryRemove(path, out _);
            }
        }

        /// <summary>视频先完成原有归档，配套结果独立等待封口并移动；失败不改变生产结论。</summary>
        internal static void Archive(string sourceVideo, string destinationVideo)
        {
            var source = Path.GetFullPath(sourceVideo);
            var destination = Path.GetFullPath(destinationVideo);
            if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
            Closing.TryGetValue(source, out var completion);
            Warnings.TryGetValue(source, out var warning);
            warning ??= WarningSink;
            Track(Task.Run(async () =>
            {
                try
                {
                    if (completion != null) await completion.ConfigureAwait(false);
                    var sidecar = source + ".aidt.jsonl";
                    if (File.Exists(sidecar)) File.Move(sidecar, destination + ".aidt.jsonl");
                }
                catch (Exception exception)
                {
                    var message = "AIDT回放记录归档失败，文件保留在 " + source + ".aidt.jsonl：" + exception.Message;
                    Trace.TraceWarning(message);
                    try { warning?.Invoke(message); } catch { /* 保存警告不得改变生产流程。 */ }
                }
            }));
        }

        /// <summary>等待指定工件所有已停止录像的JSONL封口，确保整体目录迁移时没有开放写入句柄。</summary>
        internal static Task WaitForCloseAsync(IEnumerable<string> videoPaths)
        {
            return Task.WhenAll(videoPaths.Select(path => Closing.TryGetValue(Path.GetFullPath(path), out var completion)
                ? completion : Task.CompletedTask));
        }

        /// <summary>将结束截图纳入退出等待，避免正常退出时丢失最后一件的图像。</summary>
        internal static void TrackArtifact(Task work) => Track(work);

        /// <summary>正常退出时有界等待后台文件工作，不在运行中的检测路径等待。</summary>
        internal static async Task<bool> DrainAsync(TimeSpan timeout)
        {
            var all = Task.WhenAll(Tasks.Values.ToArray());
            return await Task.WhenAny(all, Task.Delay(timeout)).ConfigureAwait(false) == all;
        }

        /// <summary>追踪后台工作并在完成时删除，避免已完成录像持续占用内存。</summary>
        private static void Track(Task task)
        {
            var id = Interlocked.Increment(ref _taskId);
            Tasks[id] = task;
            _ = task.ContinueWith(completed =>
            {
                Tasks.TryRemove(id, out _);
                if (completed.IsFaulted) Trace.TraceWarning("回放后台收尾失败：" + completed.Exception?.GetBaseException().Message);
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }
}
