using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.App;

internal sealed record ForegroundApplication(uint ProcessId, string ProcessName, string? ExecutablePath)
{
    public string DisplayName =>
        string.IsNullOrWhiteSpace(ExecutablePath)
            ? ProcessName + ".exe"
            : Path.GetFileName(ExecutablePath);
}

internal static class ForegroundApplicationDetector
{
    /// <summary>
    /// How long a cached lookup may be reused. The 250 ms watchdog asks for the foreground four times a
    /// second; reading the process name and module path opens handles in the target process, so without a
    /// cache the app did ~115k of those per eight hours for no new information.
    /// </summary>
    private const long CacheLifetimeMilliseconds = 5000;

    private static readonly object CacheLock = new();
    private static uint _cachedProcessId;
    private static ForegroundApplication? _cached;
    private static long _cachedAtTicks;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    public static IntPtr WindowFor(uint expectedPid)
    {
        var window = GetForegroundWindow();
        return window != IntPtr.Zero && GetWindowThreadProcessId(window, out var pid) != 0 && pid == expectedPid
            ? window : IntPtr.Zero;
    }

    public static ForegroundApplication? GetCurrent(out bool isOwnProcess)
    {
        isOwnProcess = false;
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out var processId) == 0 || processId == 0)
            return null;

        if (processId == Environment.ProcessId)
        {
            isOwnProcess = true;
            return null;
        }

        if (_cached is { } cached
            && _cachedProcessId == processId
            && Environment.TickCount64 - _cachedAtTicks < CacheLifetimeMilliseconds)
        {
            return cached;
        }

        try
        {
            using var process = Process.GetProcessById(checked((int)processId));
            var processName = process.ProcessName;
            string? executablePath = null;

            try
            {
                executablePath = process.MainModule?.FileName;
            }
            catch
            {
                // Some elevated or protected processes do not expose their executable path.
            }

            var application = new ForegroundApplication(processId, processName, executablePath);
            lock (CacheLock)
            {
                _cachedProcessId = processId;
                _cached = application;
                _cachedAtTicks = Environment.TickCount64;
            }

            return application;
        }
        catch
        {
            return null;
        }
    }
}
