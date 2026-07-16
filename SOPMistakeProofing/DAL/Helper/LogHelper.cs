using System;
using System.IO;
using System.Reflection;

namespace SOPMistakeProofing.DAL
{
	/// <summary>
	/// 打印日志 
	/// </summary>
	public class LogHelper
	{
		private static volatile bool _initialized;
		private static readonly object _initLock = new object();

		private static void EnsureInitialized()
		{
			if (_initialized) return;
			lock (_initLock)
			{
				if (_initialized) return;

				try
				{
					// Ensure base log directories exist (relative to app base directory)
					var baseDir = AppDomain.CurrentDomain.BaseDirectory;
					Directory.CreateDirectory(Path.Combine(baseDir, "Log", "Info"));
					Directory.CreateDirectory(Path.Combine(baseDir, "Log", "Error"));

					// Load configuration from log4net.config
					var configPath = Path.Combine(baseDir, "log4net.config");
					var configFile = new FileInfo(configPath);
					if (configFile.Exists)
					{
						log4net.Config.XmlConfigurator.ConfigureAndWatch(configFile);
					}
					else
					{
						// Fallback: try App.config if user embedded log4net section there
						log4net.Config.XmlConfigurator.Configure();
					}
				}
				finally
				{
					_initialized = true;
				}
			}
		}

		/// <summary>
		/// 普通日志
		/// </summary>
		/// <param name="message">日志内容</param>
		public static void Info(string message)
		{
			EnsureInitialized();
			var log = log4net.LogManager.GetLogger("InfoLog");
			if (log.IsInfoEnabled)
			{
				log.Info(message);
			}
		}

		/// <summary>
		/// 错误日志
		/// </summary>
		/// <param name="message">错误日志</param>
		public static void Error(string message, Exception ex)
		{
			EnsureInitialized();
			var log = log4net.LogManager.GetLogger("Error");
			if (log.IsErrorEnabled)
			{
				log.Error(message, ex);
			}
		}
	}
}
