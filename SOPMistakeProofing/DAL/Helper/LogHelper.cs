using System;
using System.IO;
using System.Text;

namespace SOPMistakeProofing.DAL
{
    /// <summary>
    /// 按日期将普通日志和错误日志写入应用目录。
    /// </summary>
    public static class LogHelper
    {
        private static readonly object WriteSync = new object();

        /// <summary>
        /// 将普通运行信息写入当天的Info日志。
        /// </summary>
        public static void Info(string message)
        {
            AppendLog("Info", "INFO", message, null);
        }

        /// <summary>
        /// 将错误信息和异常堆栈写入当天的Error日志。
        /// </summary>
        public static void Error(string message, Exception exception)
        {
            AppendLog("Error", "ERROR", message, exception);
        }

        /// <summary>
        /// 使用进程内锁追加单条日志，保持原有Log分类和按日文件结构。
        /// </summary>
        private static void AppendLog(
            string category,
            string level,
            string message,
            Exception exception)
        {
            var directory = Path.Combine(AppContext.BaseDirectory, "Log", category);
            var filePath = Path.Combine(directory, DateTime.Now.ToString("yyyyMMdd") + ".ini");
            var builder = new StringBuilder()
                .AppendLine()
                .Append('[')
                .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                .Append("] ")
                .Append(level)
                .Append(' ')
                .AppendLine(message ?? string.Empty);
            if (exception != null)
            {
                builder.AppendLine(exception.ToString());
            }

            lock (WriteSync)
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(filePath, builder.ToString(), Encoding.UTF8);
            }
        }
    }
}
