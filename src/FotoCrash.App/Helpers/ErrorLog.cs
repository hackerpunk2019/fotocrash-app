using System.IO;
using FotoCrash.App.Services;

namespace FotoCrash.App.Helpers;

/// <summary>Log diagnostico locale (portable-friendly) sotto LocalAppData.</summary>
public static class ErrorLog
{
    public static string LogDirectory => AppPaths.LogsDirectory;

    public static string TodayLogPath =>
        Path.Combine(LogDirectory, $"photocrash-{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string context, Exception? ex = null)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var line =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}" +
                (ex is null ? string.Empty : Environment.NewLine + ex) +
                Environment.NewLine;
            File.AppendAllText(TodayLogPath, line);
        }
        catch
        {
            /* best-effort */
        }
    }

    public static void OpenLogFolder()
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = LogDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            Write("OpenLogFolder", ex);
        }
    }
}
