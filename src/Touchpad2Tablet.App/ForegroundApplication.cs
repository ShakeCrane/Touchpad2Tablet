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

internal static class ActivationPolicy
{
    public const string AlwaysOn = "AlwaysOn";
    public const string Whitelist = "Whitelist";
    public const string Blacklist = "Blacklist";
    public const string AlwaysOff = "AlwaysOff";

    public static bool ShouldActivate(
        string? mode,
        ForegroundApplication? foreground,
        IReadOnlyCollection<string> whitelist,
        IReadOnlyCollection<string> blacklist)
    {
        if (string.Equals(mode, AlwaysOn, StringComparison.OrdinalIgnoreCase))
            return true;

        if (string.Equals(mode, AlwaysOff, StringComparison.OrdinalIgnoreCase))
            return false;

        if (foreground is null)
            return false;

        return mode switch
        {
            Whitelist => Matches(foreground, whitelist),
            Blacklist => !Matches(foreground, blacklist),
            _ => false
        };
    }

    public static bool Matches(ForegroundApplication application, IReadOnlyCollection<string> entries)
    {
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry))
                continue;

            if (!string.IsNullOrWhiteSpace(application.ExecutablePath)
                && string.Equals(NormalizePath(entry), NormalizePath(application.ExecutablePath),
                    StringComparison.OrdinalIgnoreCase))
                return true;

            var configuredName = Path.GetFileNameWithoutExtension(entry);
            if (!string.IsNullOrWhiteSpace(configuredName)
                && string.Equals(configuredName, application.ProcessName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim();
        }
    }
}
