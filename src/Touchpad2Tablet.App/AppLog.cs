using System.IO;
using System.Text;

namespace Touchpad2Tablet.App;

/// <summary>
/// Small rolling text log so a failed activation can be diagnosed after the fact without a debugger.
/// Bounded by file size and file count; never logs touch coordinates or foreground application paths.
/// </summary>
internal static class AppLog
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private const int MaxFiles = 5;
    private static readonly object Sync = new();

    private static string DirectoryPath =>
        Path.Combine(SettingsStore.DirectoryPath, "logs");

    private static string FilePath =>
        Path.Combine(DirectoryPath, $"app-{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(DirectoryPath);
                var path = FilePath;
                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxBytes)
                    Rotate(path);

                File.AppendAllText(
                    path,
                    $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}",
                    new UTF8Encoding(false));
            }
        }
        catch
        {
            // Logging must never break the input path.
        }
    }

    private static void Rotate(string path)
    {
        var archive = Path.Combine(
            Path.GetDirectoryName(path)!,
            $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:HHmmss}.log");
        File.Move(path, archive, overwrite: true);

        var files = new DirectoryInfo(Path.GetDirectoryName(path)!)
            .GetFiles("app-*.log")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .Skip(MaxFiles);
        foreach (var file in files)
        {
            try { file.Delete(); } catch { }
        }
    }
}
