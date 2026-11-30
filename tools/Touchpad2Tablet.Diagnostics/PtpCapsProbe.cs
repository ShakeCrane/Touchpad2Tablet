using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Hid;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Reads the Precision Touchpad's parsed capability tables through Raw Input preparsed data, which
/// works even though the input stack holds the collection open. This proves whether the fields the
/// receiver needs (Tip Switch 0x42, Confidence 0x47, Contact ID 0x51, Contact Count 0x54, X/Y) are
/// actually present for every contact on this device, instead of finding out when a finger touches it.
/// STATUS: experimental. The raw cap dump is authoritative; the HIDP_BUTTON_CAPS field offsets used
/// for the summary line are still being calibrated, so trust the hex dump, not the yes/no line.
/// </summary>
internal static class PtpCapsProbe
{
    private const int RidInput = 0x10000003;
    private const uint RidiPreparsedData = 0x20000005;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public IntPtr Handle;
        public uint Type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Caps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ButtonCaps
    {
        public ushort UsagePage;
        public byte ReportId;
        public byte IsAlias;
        public ushort BitField;
        public ushort LinkCollection;
        public ushort LinkUsage;
        public ushort LinkUsagePage;
        public byte IsRange;
        public byte IsStringRange;
        public byte IsDesignatorRange;
        public byte IsAbsolute;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 20)]
        public byte[] Reserved;
        public ushort UsageMin;
        public ushort UsageMax;
        public ushort StringMin;
        public ushort StringMax;
        public ushort DesignatorMin;
        public ushort DesignatorMax;
        public ushort DataIndexMin;
        public ushort DataIndexMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct LinkNode
    {
        public ushort LinkUsage;
        public ushort LinkUsagePage;
        public ushort Parent;
        public ushort NumberOfChildren;
        public ushort NextSibling;
        public ushort FirstChild;
        public uint Flags;
        public IntPtr UserContext;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceList([Out] RawInputDevice[]? list, ref uint count, uint size);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsed, out Caps caps);

    [DllImport("hid.dll")]
    private static extern int HidP_GetButtonCaps(
        int reportType, [Out] byte[] buttonCaps, ref ushort count, IntPtr preparsed);

    [DllImport("hid.dll")]
    private static extern int HidP_GetLinkCollectionNodes(
        [Out] LinkNode[] nodes, ref uint count, IntPtr preparsed);

    public static int Run(string[] args)
    {
        uint count = 0;
        if (GetRawInputDeviceList(null, ref count, (uint)Marshal.SizeOf<RawInputDevice>()) != 0 && count == 0)
            return 1;

        var list = new RawInputDevice[count];
        if (GetRawInputDeviceList(list, ref count, (uint)Marshal.SizeOf<RawInputDevice>()) == uint.MaxValue)
            return 1;

        var found = 0;
        for (var i = 0; i < count; i++)
        {
            if (list[i].Type != 2) // RIM_TYPEHID
                continue;

            var size = 0u;
            _ = GetRawInputDeviceInfo(list[i].Handle, RidiPreparsedData, IntPtr.Zero, ref size);
            if (size == 0)
                continue;

            var buffer = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputDeviceInfo(list[i].Handle, RidiPreparsedData, buffer, ref size) == uint.MaxValue)
                    continue;

                if (HidP_GetCaps(buffer, out var caps) != 0x00110000)
                    continue;

                if (caps.UsagePage != HidUsagePages.Digitizer || caps.Usage != HidUsagePages.DigitizerTouchPad)
                    continue;

                found++;
                Console.WriteLine();
                Console.WriteLine($"touchpad collection: usage {caps.UsagePage:X2}/{caps.Usage:X2} "
                    + $"inputReport={caps.InputReportByteLength} links={caps.NumberLinkCollectionNodes} "
                    + $"buttonsCaps={caps.NumberInputButtonCaps} valueCaps={caps.NumberInputValueCaps}");

                var nodes = new LinkNode[Math.Max(1, (int)caps.NumberLinkCollectionNodes)];
                var nodeCount = (uint)nodes.Length;
                if (HidP_GetLinkCollectionNodes(nodes, ref nodeCount, buffer) == 0x00110000)
                {
                    foreach (var node in nodes.Take((int)nodeCount))
                    {
                        var type = node.Flags & 0xFF;
                        if (type == 4)
                            Console.WriteLine($"  application collection {node.LinkUsagePage:X2}/{node.LinkUsage:X2}");
                        else if (type == 5)
                            Console.WriteLine($"  logical collection {node.LinkUsagePage:X2}/{node.LinkUsage:X2} (parent {node.Parent})");
                    }
                }

                if (caps.NumberInputButtonCaps > 0)
                {
                    var parsed = ReadButtonCaps(buffer, caps);
                    Console.WriteLine($"  buttons ({parsed.Count}):");
                    foreach (var capsStruct in parsed)
                    {
                        var usage = capsStruct.IsRange != 0
                            ? $"{capsStruct.UsageMin:X2}..{capsStruct.UsageMax:X2}"
                            : $"{capsStruct.UsageMin:X2}";
                        Console.WriteLine($"    link={capsStruct.LinkCollection} report={capsStruct.ReportId} "
                            + $"page={capsStruct.UsagePage:X2} usages={usage}");
                    }

                    bool Has(ushort usage) => parsed.Any(c =>
                        c.UsagePage == HidUsagePages.Digitizer && c.UsageMin == usage);
                    var links = parsed
                        .Where(c => c.UsagePage == HidUsagePages.Digitizer && c.LinkCollection > 0)
                        .Select(c => c.LinkCollection)
                        .Distinct()
                        .Count();
                    Console.WriteLine($"  contact link collections with 0x0D buttons: {links}");
                    Console.WriteLine($"  TipSwitch 0x42={(Has(0x42) ? "yes" : "NO")} "
                        + $"Confidence 0x47={(Has(0x47) ? "yes" : "NO")} "
                        + $"ContactId 0x51={(Has(0x51) ? "yes" : "NO")} "
                        + $"ContactCount 0x54={(Has(0x54) ? "yes" : "NO")}");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        if (found == 0)
            Console.WriteLine("no precision touchpad collection found");
        return 0;
    }

    private static List<ButtonCaps> ReadButtonCaps(IntPtr preparsed, Caps caps)
    {
        var result = new List<ButtonCaps>();
        var size = 64; // HIDP_BUTTON_CAPS as returned by HidP_GetButtonCaps on x64 (usage union at +56).
        var array = new byte[caps.NumberInputButtonCaps * size];
        var count = caps.NumberInputButtonCaps;
        if (HidP_GetButtonCaps(0, array, ref count, preparsed) != 0x00110000)
            return result;

        var handle = GCHandle.Alloc(array, GCHandleType.Pinned);
        try
        {
            var baseAddress = handle.AddrOfPinnedObject();
            var dumpLength = Math.Min(array.Length, 160);
            var hex = new string[Math.Max(0, dumpLength)];
            for (var i = 0; i < dumpLength; i++)
                hex[i] = array[i].ToString("X2");
            Console.WriteLine("  raw button caps: " + string.Join(" ", hex));
            for (var i = 0; i < count; i++)
            {
                var entry = IntPtr.Add(baseAddress, i * size);
                result.Add(new ButtonCaps
                {
                    UsagePage = (ushort)Marshal.ReadInt16(entry, 0),
                    ReportId = Marshal.ReadByte(entry, 2),
                    LinkCollection = (ushort)Marshal.ReadInt16(entry, 6),
                    IsRange = Marshal.ReadByte(entry, 12),
                    UsageMin = (ushort)Marshal.ReadInt16(entry, 56),
                    UsageMax = (ushort)Marshal.ReadInt16(entry, 58)
                });
            }
        }
        finally
        {
            handle.Free();
        }

        return result;
    }
}
