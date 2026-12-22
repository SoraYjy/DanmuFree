using System;
using System.IO;

namespace DanmuFree.App.Services;

/// <summary>
/// Append-only file logger writing to <c>%AppData%/DanmuFree/log.txt</c>.
/// All writes are serialized through an internal lock so the logger is safe
/// to call from multiple threads.
/// </summary>
public sealed class FileLogger
{
    // 数据目录走 AppPaths（v2.0.0 两实例制：验收实例在 %AppData%/DanmuFree-debug，见 AppPaths 注释）。
    private static string LogPath => Path.Combine(AppPaths.Root, "log.txt");

    private readonly object _gate = new();

    public void Info(string message) => Write("INFO ", message);

    public void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message} | {exception}");

    private void Write(string level, string message)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(
                LogPath,
                $"{DateTime.Now:HH:mm:ss} [{level}] {message}{Environment.NewLine}");
        }
    }
}
