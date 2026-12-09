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

    private static readonly string DirectoryPath =
        Path.Combine(SettingsStore.DirectoryPath, "logs");

    /// <summary>Last day whose files were trimmed; trimming used to happen only when a file hit its size cap.</summary>
    private static DateTime _lastTrimDate;

    private static string FilePath =>
        Path.Combine(DirectoryPath, $"app-{DateTime.Now:yyyyMMdd}.log");

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(DirectoryPath);

                // A user who runs the app for a few minutes a day never reaches the size cap, so the file count
                // was unbounded for them. Trim once per day as well.
                var today = DateTime.Today;
                if (_lastTrimDate != today)
                {
                    _lastTrimDate = today;
                    Trim(DirectoryPath);
                }

                var path = FilePath;
                var info = new FileInfo(path);
                var rotated = false;
                if (info.Exists && info.Length > MaxBytes)
                {
                    Rotate(path);
                    rotated = true;
                }

                File.AppendAllText(
                    path,
                    $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}",
                    new UTF8Encoding(false));

                if (rotated)
                    Trim(DirectoryPath);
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

        Trim(Path.GetDirectoryName(path)!);
    }

    private static void Trim(string directory)
    {
        try
        {
            var files = new DirectoryInfo(directory)
                .GetFiles("app-*.log")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(MaxFiles);
            foreach (var file in files)
            {
                try { file.Delete(); } catch { }
            }
        }
        catch
        {
        }
    }
}
