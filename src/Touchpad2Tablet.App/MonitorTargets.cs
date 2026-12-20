using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.App;

/// <summary>One monitor in virtual-screen coordinates, as the pen mapping needs it.</summary>
internal readonly record struct MonitorTarget(int X, int Y, int Width, int Height, bool IsPrimary,
    string Name, double Scale, string Key = "")
{
    public double Aspect => Height <= 0 ? 16d / 9d : Width / (double)Height;
}

/// <summary>
/// Enumerates monitors so the pen can be mapped to the whole desktop or to one chosen display. The
/// primary display comes first, which makes the index stable for the settings UI.
/// </summary>
internal static class MonitorTargets
{
    private const uint MonitorInfoPrimary = 0x00000001;

    /// <summary>
    /// Effective scale of one display (1.0 at 96 DPI, 2.0 at 192). Mixed-DPI layouts need it to spread the pen range
    /// by DIP size instead of by raw pixels.
    /// </summary>
    private static double ScaleOf(IntPtr monitor)
    {
        try
        {
            if (GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out var dpiX, out _) == 0 && dpiX > 0)
                return dpiX / 96d;
        }
        catch
        {
            // the shcore entry point is missing before Windows 8.1
        }

        return 1d;
    }

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);


    public static IReadOnlyList<MonitorTarget> Enumerate()
    {
        var targets = new List<MonitorTarget>();

        try
        {
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
            {
                var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
                if (!GetMonitorInfo(monitor, ref info))
                    return true;

                var bounds = info.Monitor;
                var name = L10n.F($"显示器 {targets.Count + 1}（{bounds.Right - bounds.Left} × {bounds.Bottom - bounds.Top}")
                    + ((info.Flags & MonitorInfoPrimary) != 0 ? L10n.T("，主屏") : string.Empty) + L10n.T("）");
                targets.Add(new MonitorTarget(
                    bounds.Left,
                    bounds.Top,
                    bounds.Right - bounds.Left,
                    bounds.Bottom - bounds.Top,
                    (info.Flags & MonitorInfoPrimary) != 0,
                    name,
                    ScaleOf(monitor), DeviceKey(info.Device)));
                return true;
            }, IntPtr.Zero);
        }
        catch
        {
            // A machine without working monitor enumeration still gets the virtual screen fallback below.
        }

        if (targets.Count == 0)
        {
            var (x, y, width, height) = PointerInterop.VirtualScreen();
            targets.Add(new MonitorTarget(x, y, width, height, true, L10n.T("主显示器"), 1d));
        }

        // Primary first, then left-to-right by position.
        return targets
            .OrderByDescending(t => t.IsPrimary)
            .ThenBy(t => t.X)
            .ThenBy(t => t.Y)
            .ToArray();
    }

    /// <summary>The rectangle the pen should span for the given mode and index.</summary>
    public static (int X, int Y, int Width, int Height) Resolve(string? mode, int index, IReadOnlyList<MonitorTarget> monitors)
    {
        if (string.Equals(mode, "primary", StringComparison.OrdinalIgnoreCase))
        {
            var primary = monitors.FirstOrDefault(m => m.IsPrimary);
            if (primary.Width > 0)
                return (primary.X, primary.Y, primary.Width, primary.Height);
        }
        else if (string.Equals(mode, "index", StringComparison.OrdinalIgnoreCase)
                 && index >= 0 && index < monitors.Count)
        {
            var chosen = monitors[index];
            return (chosen.X, chosen.Y, chosen.Width, chosen.Height);
        }

        // "all" (and any unknown value): the whole virtual desktop, the original behaviour.
        return PointerInterop.VirtualScreen();
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    public static GameDisplay? ForWindow(IntPtr window)
    {
        if (window == IntPtr.Zero)
            return null;
        var monitor = MonitorFromWindow(window, 0);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
            return null;
        var rect = info.Monitor;
        var (x, y, width, height) = PointerInterop.VirtualScreen();
        return GameDisplay.Create(rect.Left, rect.Top, rect.Right, rect.Bottom, x, y, width, height);
    }

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    // Only a local digest is saved. Display paths must not enter logs or feedback.
    private static string DeviceKey(string? adapter)
    {
        if (string.IsNullOrWhiteSpace(adapter)) return "";
        var device = new DisplayDevice { Size = Marshal.SizeOf<DisplayDevice>() };
        if (!EnumDisplayDevices(adapter, 0, ref device, 1) || string.IsNullOrEmpty(device.Id)) return "";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(device.Id.ToUpperInvariant())));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(string adapter, uint index, ref DisplayDevice device, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
}
