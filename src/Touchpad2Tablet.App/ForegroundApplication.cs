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
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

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

            return new ForegroundApplication(processId, processName, executablePath);
        }
        catch
        {
            return null;
        }
    }
}
