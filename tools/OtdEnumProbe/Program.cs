using System.Runtime.InteropServices;
using HidSharp;

namespace OtdEnumProbe;

/// <summary>
/// Asks the same HID library OpenTabletDriver asks (HidSharpCore) what it can see, and compares that with a plain
/// SetupAPI enumeration of the same HID interface class. The difference is the answer to "the device is there,
/// why does osu!lazer not find it": either the interface is missing from the list, or the library drops it while
/// opening it.
/// </summary>
internal static class Program
{
    private const int TargetVendor = 0x172F;  // Waltop: the id the virtual tablet claims
    private const int TargetProduct = 0x0032; // Slim Tablet 5.8", a configuration OTD ships

    private static int Main(string[] args)
    {
        var showAll = args.Contains("--all", StringComparer.OrdinalIgnoreCase);

        var library = DeviceList.Local.GetHidDevices().ToList();
        var libraryPaths = library.Select(device => device.DevicePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var system = EnumerateInterfacePaths();
        var missing = system.Where(path => !libraryPaths.Contains(path)).ToList();

        Console.WriteLine($"setupapi:   {system.Count} HID interface(s)");
        Console.WriteLine($"hidsharpcore:{library.Count,3} HID device(s) OTD's library accepted");
        Console.WriteLine($"difference: {missing.Count} interface(s) invisible to OTD");

        foreach (var path in missing)
            Console.WriteLine("  dropped: " + path);

        var target = library.Count(device => device.VendorID == TargetVendor && device.ProductID == TargetProduct);
        if (showAll)
        {
            foreach (var device in library)
                Console.WriteLine($"  kept {device.VendorID:X4}:{device.ProductID:X4} {device.GetProductName()}");
        }

        if (target > 0)
        {
            Console.WriteLine();
            Console.WriteLine($"PASS: HidSharpCore (and therefore OpenTabletDriver) lists {target} device(s) "
                + $"with id {TargetVendor:X4}:{TargetProduct:X4}");
            return 0;
        }

        Console.WriteLine();
        Console.WriteLine($"FAIL: HidSharpCore lists no device with id {TargetVendor:X4}:{TargetProduct:X4}");
        return 1;
    }

    // ---------------------------------------------------------------- minimal SetupAPI enumeration

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid guid);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid classGuid, uint index,
        ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data,
        IntPtr detail, int size, ref int required, IntPtr info);

    private static List<string> EnumerateInterfacePaths()
    {
        var paths = new List<string>();
        HidD_GetHidGuid(out var guid);

        // DIGCF_PRESENT (0x02) | DIGCF_DEVICEINTERFACE (0x10): exactly what both sides use.
        var set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12);
        if (set == IntPtr.Zero || set == new IntPtr(-1))
            return paths;

        var data = new SpDeviceInterfaceData { Size = Marshal.SizeOf<SpDeviceInterfaceData>() };
        for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data); i++)
        {
            var required = 0;
            SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, ref required, IntPtr.Zero);
            if (required <= 0)
                continue;

            var buffer = Marshal.AllocHGlobal(required);
            try
            {
                // The first field is a DWORD size; the path follows it (4 bytes on x64, 6 on x86).
                Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                if (SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, ref required, IntPtr.Zero))
                    paths.Add(Marshal.PtrToStringUni(IntPtr.Add(buffer, 4)) ?? "");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return paths.Where(path => path.Length > 0).ToList();
    }
}
