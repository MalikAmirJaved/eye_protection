using System;
using System.IO;
using System.Text;

namespace EyeProtection.Services;

public static class Log
{
    private static readonly object SyncRoot = new();

    public static void Info(string message) => Write("INFO", message, null);

    public static void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private static void Write(string level, string message, Exception? exception)
    {
        try
        {
            lock (SyncRoot)
            {
                Directory.CreateDirectory(AppPaths.ConfigDirectory);

                var logFile = new FileInfo(AppPaths.LogFile);
                if (logFile.Exists && logFile.Length > 1_000_000)
                {
                    File.Move(AppPaths.LogFile, AppPaths.LogFile + ".old", overwrite: true);
                }

                var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{level}] {message}";
                if (exception is not null)
                {
                    line += Environment.NewLine + exception;
                }

                File.AppendAllText(AppPaths.LogFile, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
            // Logging must never take the application down.
        }
    }
}
