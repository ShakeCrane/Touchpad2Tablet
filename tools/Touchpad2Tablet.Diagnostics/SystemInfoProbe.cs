using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

internal static class SystemInfoProbe
{
    private const int SmDigitizer = 94;
    private const int SmMaximumTouches = 95;
    private const int SmTabletPc = 86;
    private const int SmMousePresent = 19;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    public static int Run()
    {
        var digitizer = GetSystemMetrics(SmDigitizer);
        Console.WriteLine($"SM_DIGITIZER=0x{digitizer:X} "
            + $"(integrated={(digitizer & 0x1) != 0}, externalPen={(digitizer & 0x2) != 0}, "
            + $"multiInput={(digitizer & 0x4) != 0}, ready={(digitizer & 0x8) != 0})");
        Console.WriteLine($"SM_MAXIMUMTOUCHES={GetSystemMetrics(SmMaximumTouches)}");
        Console.WriteLine($"SM_TABLETPC={GetSystemMetrics(SmTabletPc)}");
        Console.WriteLine($"SM_MOUSEPRESENT={GetSystemMetrics(SmMousePresent)}");

        const int capacity = 32;
        var size = Marshal.SizeOf<PointerInterop.PointerDeviceInfo>();
        var buffer = Marshal.AllocHGlobal(capacity * size);
        try
        {
            // GetPointerDevices takes deviceCount as in/out: it must be pre-set to the buffer capacity.
            var count = (uint)capacity;
            if (!PointerInterop.GetPointerDevices(ref count, buffer))
            {
                Console.WriteLine("GetPointerDevices failed: " + Marshal.GetLastWin32Error());
                return 1;
            }

            count = Math.Min(count, capacity);
            Console.WriteLine($"GetPointerDevices count={count}");
            for (var i = 0; i < count; i++)
            {
                var info = Marshal.PtrToStructure<PointerInterop.PointerDeviceInfo>(
                    IntPtr.Add(buffer, i * size));
                var type = PointerInterop.DeviceTypeName(info.PointerDeviceType);
                var name = (info.ProductString ?? string.Empty).Replace("\0", string.Empty);
                Console.WriteLine(
                    $"  {type,-8} \"{name}\" maxContacts={info.MaxActiveContacts} "
                    + $"cursorId={info.StartingCursorId} device=0x{info.Device.ToInt64():X} "
                    + $"monitor=0x{info.Monitor.ToInt64():X} orientation={info.DisplayOrientation}");            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return 0;
    }
}

