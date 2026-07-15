using System;
using System.IO;
using System.Threading;

namespace QibixResetTool
{
    /// <summary>
    /// Simple file-based logger for production use
    /// </summary>
    public static class Logger
    {
        private static readonly object _lock = new object();
        private static string _logFilePath;
        private static bool _initialized = false;

        /// <summary>
        /// Initialize logger with log file path
        /// </summary>
        public static void Initialize(string logFilePath = null)
        {
            if (_initialized)
                return;

            lock (_lock)
            {
                if (_initialized)
                    return;

                if (string.IsNullOrEmpty(logFilePath))
                {
                    // Default to logs directory in application folder
                    string appDir = AppDomain.CurrentDomain.BaseDirectory;
                    string logsDir = Path.Combine(appDir, "logs");
                    
                    try
                    {
                        if (!Directory.Exists(logsDir))
                        {
                            Directory.CreateDirectory(logsDir);
                        }
                    }
                    catch
                    {
                        // Fallback to temp directory if can't create logs folder
                        logsDir = Path.GetTempPath();
                    }

                    // Log file with date: QibixResetTool_2024-01-15.log
                    string fileName = $"QibixResetTool_{DateTime.Now:yyyy-MM-dd}.log";
                    logFilePath = Path.Combine(logsDir, fileName);
                }

                _logFilePath = logFilePath;
                _initialized = true;

                LogInfo("=== Qibix Reset Tool Started ===");
                LogInfo($"Log file: {_logFilePath}");
            }
        }

        /// <summary>
        /// Log an informational message
        /// </summary>
        public static void LogInfo(string message)
        {
            Log("INFO", message);
        }

        /// <summary>
        /// Log a warning message
        /// </summary>
        public static void LogWarning(string message)
        {
            Log("WARN", message);
        }

        /// <summary>
        /// Log an error message
        /// </summary>
        public static void LogError(string message)
        {
            Log("ERROR", message);
        }

        /// <summary>
        /// Log a debug message (also writes to Debug output)
        /// </summary>
        public static void LogDebug(string message)
        {
            System.Diagnostics.Debug.WriteLine(message);
            Log("DEBUG", message);
        }

        /// <summary>
        /// Internal logging method
        /// </summary>
        private static void Log(string level, string message)
        {
            if (!_initialized)
            {
                Initialize();
            }

            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string logEntry = $"[{timestamp}] [{level}] {message}";

            lock (_lock)
            {
                try
                {
                    // Append to log file
                    File.AppendAllText(_logFilePath, logEntry + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    // If file logging fails, at least try Debug output
                    System.Diagnostics.Debug.WriteLine($"Logging failed: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine(logEntry);
                }
            }
        }

        /// <summary>
        /// Get the current log file path
        /// </summary>
        public static string GetLogFilePath()
        {
            if (!_initialized)
                Initialize();
            return _logFilePath;
        }
    }
}
