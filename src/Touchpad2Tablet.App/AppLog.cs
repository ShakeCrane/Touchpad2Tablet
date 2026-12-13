using System.IO;
using System.Threading;
using System.Text;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

/// <summary>
/// Small rolling text log so a failed activation can be diagnosed after the fact without a debugger.
///
/// Bounded by file size (2 MB) and file count (5), rotated daily. The line this replaced claimed it "never logs touch
/// coordinates or foreground application paths" - both were untrue, and the device interface path was written on every
/// start while the report promised never to include it. What it actually contains is written down for the reader in
/// docs/PRIVACY.md ("Logs"), and LogPrivacyPromiseTests keeps the two in step:
///
///   - no device interface or instance paths (only whether one is selected),
///   - no full paths from exceptions or the installer (type, HResult and method instead),
///   - foreground application names *are* written, per activation, because "which program was in front" is the
///     question the log exists to answer,
///   - one pen coordinate per session, and a 20 Hz coordinate trace only with --trace-reports.
/// </summary>
internal static class AppLog
{
    /// <summary>The folder the rolling log files live in.</summary>
    public static string LogDirectory => DirectoryPath;

    private const long MaxBytes = 2 * 1024 * 1024;
    private const int MaxFiles = 5;
    private static readonly object Sync = new();

    private static readonly string DirectoryPath =
        Path.Combine(SettingsStore.DirectoryPath, "logs");

    /// <summary>Last day whose files were trimmed; trimming used to happen only when a file hit its size cap.</summary>
    private static DateTime _lastTrimDate;

    private static string FilePath =>
        Path.Combine(DirectoryPath, $"app-{DateTime.Now:yyyyMMdd}.log");

    private static readonly LogBuffer Buffer = new();
    private static readonly AutoResetEvent Pending = new(false);
    private static Thread? _writer;
    private static long _reportedDropped;

    /// <summary>
    /// Queues a line. Safe from any thread, including the frame thread: no file access and no shared lock with the
    /// disk. The old version appended synchronously behind a process-wide lock, so a slow disk (or an antivirus
    /// scan) stalled the pen, and the UI thread competed for the same lock.
    /// </summary>
    public static void Write(string message)
    {
        try
        {
            Buffer.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}");
            EnsureWriter();
            Pending.Set();
        }
        catch
        {
            // Logging must never break the input path.
        }
    }

    /// <summary>Writes whatever is still queued. Called when the process is about to exit.</summary>
    public static void Flush()
    {
        try
        {
            Drain();
        }
        catch
        {
            // As above: nothing here may take the process down.
        }
    }

    private static void EnsureWriter()
    {
        if (_writer is not null)
            return;

        lock (Sync)
        {
            if (_writer is not null)
                return;

            _writer = new Thread(() =>
            {
                while (true)
                {
                    Pending.WaitOne(500);
                    Drain();
                }
            })
            {
                IsBackground = true,
                Name = "touchpad2tablet-log"
            };

            _writer.Start();
        }
    }

    private static void Drain()
    {
        var lines = Buffer.Drain();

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
                if (info.Exists && info.Length > MaxBytes)
                    Rotate(path);

                var text = new StringBuilder();
                var dropped = Buffer.Dropped;
                if (dropped > _reportedDropped)
                {
                    text.Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} log: {dropped - _reportedDropped} line(s) dropped "
                                + "(the disk could not keep up)" + Environment.NewLine);
                    _reportedDropped = dropped;
                }

                foreach (var line in lines)
                    text.Append(line).Append(Environment.NewLine);

                if (text.Length == 0)
                    return;

                File.AppendAllText(path, text.ToString(), new UTF8Encoding(false));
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
