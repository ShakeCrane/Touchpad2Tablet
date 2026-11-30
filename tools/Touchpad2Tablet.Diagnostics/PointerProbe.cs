using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>Windows pointer-device and cursor observations used to prove whether HID output is consumed.</summary>
internal static class PointerProbe
{
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PointerDeviceInfo
    {
        public uint DisplayOrientation;
        public IntPtr Device;
        public int PointerDeviceType;
        public IntPtr Monitor;
        public uint StartingCursorId;
        public ushort MaxActiveContacts;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 520)]
        public string ProductString;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerDevices(ref uint deviceCount, IntPtr pointerDevices);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    public static (int X, int Y) Cursor()
    {
        GetCursorPos(out var point);
        return (point.X, point.Y);
    }

    public static (int Width, int Height, int X, int Y) VirtualScreen() =>
        (GetSystemMetrics(SmCxVirtualScreen), GetSystemMetrics(SmCyVirtualScreen),
         GetSystemMetrics(SmXVirtualScreen), GetSystemMetrics(SmYVirtualScreen));

    public static IReadOnlyList<string> Devices()
    {
        var results = new List<string>();
        const int capacity = 64;
        var size = Marshal.SizeOf<PointerDeviceInfo>();
        var buffer = Marshal.AllocHGlobal(capacity * size);
        try
        {
            // GetPointerDevices takes deviceCount as in/out: pre-set it to the buffer capacity.
            var count = (uint)capacity;
            if (!GetPointerDevices(ref count, buffer))
                return results;

            count = Math.Min(count, capacity);
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<PointerDeviceInfo>(IntPtr.Add(buffer, i * size));
                var type = PointerInterop.DeviceTypeName(info.PointerDeviceType);
                var name = (info.ProductString ?? string.Empty).Replace("\0", string.Empty);
                results.Add(
                    $"{type} \"{name}\" maxContacts={info.MaxActiveContacts} "
                    + $"cursorId={info.StartingCursorId} orientation={info.DisplayOrientation}");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return results;
    }
}

/// <summary>Writes one virtual pen report and reports the observable result instead of assuming success.</summary>
internal static class VirtualPenProbe
{
    public static int Run(string[] args)
    {
        var filter = Value(args, "--channel") ?? "tablethid";
        var x = double.Parse(Value(args, "--x") ?? "0.25");
        var y = double.Parse(Value(args, "--y") ?? "0.25");
        var status = byte.Parse(Value(args, "--status") ?? "3");
        var release = args.Contains("--release", StringComparer.OrdinalIgnoreCase);

        var (all, _) = HidDeviceEnumerator.EnumerateDetailed();

        var channels = all
            .Where(d => d.OutputReportByteLength == 65 && d.UsagePage == 0xFF00)
            .Where(d => d.DevicePath.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Console.WriteLine($"control channels matching '{filter}': {channels.Length}");
        if (channels.Length == 0)
            return 1;

        foreach (var channel in channels)
        {
            var siblings = all.Where(d => d.DeviceGroupKey == channel.DeviceGroupKey).ToArray();
            Console.WriteLine();
            Console.WriteLine($"channel {channel.UsagePage:X2}/{channel.Usage:X2} out={channel.OutputReportByteLength}");
            foreach (var sibling in siblings)
                Console.WriteLine($"  sibling {sibling.UsagePage:X2}/{sibling.Usage:X2} in/out={sibling.InputReportByteLength}/{sibling.OutputReportByteLength}");

            using var connection = HidDeviceConnection.TryOpen(channel.DevicePath, writable: true);
            if (connection is null)
            {
                Console.WriteLine("  open for write: DENIED (CreateFile failed)");
                continue;
            }

            Console.WriteLine("  open for write: ok");

            var (beforeX, beforeY) = PointerProbe.Cursor();
            var (width, height, originX, originY) = PointerProbe.VirtualScreen();
            var targetX = 32767 * x;
            var targetY = 32767 * y;

            var report = BuildDigitizerReport((ushort)targetX, (ushort)targetY, status);
            var ok = connection.TryWriteReport(report, out var written, out var error);
            Console.WriteLine($"  write status={status} x={targetX:F0} y={targetY:F0} => ok={ok} written={written} error={error}");

            Thread.Sleep(60);
            var (afterX, afterY) = PointerProbe.Cursor();
            var expectedX = originX + x * width;
            var expectedY = originY + y * height;
            Console.WriteLine($"  cursor before=({beforeX},{beforeY}) after=({afterX},{afterY}) expected閳?{expectedX:F0},{expectedY:F0})");
            Console.WriteLine($"  cursor moved={(afterX != beforeX || afterY != beforeY)} "
                + $"distanceToExpected={Math.Sqrt(Math.Pow(afterX - expectedX, 2) + Math.Pow(afterY - expectedY, 2)):F0}px");

            if (release)
            {
                var releaseReport = BuildDigitizerReport((ushort)targetX, (ushort)targetY, 0);
                var released = connection.TryWriteReport(releaseReport, out _, out var releaseError);
                Console.WriteLine($"  release ok={released} error={releaseError}");
            }
        }

        Console.WriteLine();
        Console.WriteLine("Windows pointer devices:");
        foreach (var device in PointerProbe.Devices())
            Console.WriteLine("  " + device);

        return 0;
    }

    private static byte[] BuildDigitizerReport(ushort x, ushort y, byte status)
    {
        var report = new byte[65];
        // VMulti control report: header (report id + payload length), then the inner digitizer report.
        report[0] = 0x40;
        report[1] = 6;
        report[2] = 0x05;
        report[3] = status;
        report[4] = (byte)(x & 0xFF);
        report[5] = (byte)(x >> 8);
        report[6] = (byte)(y & 0xFF);
        report[7] = (byte)(y >> 8);
        return report;
    }

    private static string? Value(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }

        return null;
    }
}


