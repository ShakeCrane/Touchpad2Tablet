using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Core.Hid;

/// <summary>
/// Enumerates every present HID collection through SetupAPI and reads its caps from the
/// device itself (not from the PnP friendly name). This is the single source of truth used
/// to identify the physical touchpad, real pen tablets and any virtual output device.
/// </summary>
public static class HidDeviceEnumerator
{
    public static IReadOnlyList<HidDeviceInfo> Enumerate() => EnumerateDetailed().Devices;

    /// <summary>Enumerates devices and reports interfaces that could not be inspected, with the Win32 reason.</summary>
    public static (IReadOnlyList<HidDeviceInfo> Devices, IReadOnlyList<(string Path, string Error)> Failures) EnumerateDetailed()
    {
        var results = new List<HidDeviceInfo>();
        var failures = new List<(string Path, string Error)>();
        var classGuid = HidNative.HidInterfaceClassGuid;
        var set = HidNative.SetupDiGetClassDevs(
            ref classGuid, null, IntPtr.Zero,
            HidNative.DigcfPresent | HidNative.DigcfDeviceInterface);

        if (set == new IntPtr(-1))
            return (results, failures);

        try
        {
            for (uint index = 0; ; index++)
            {
                var interfaceData = new HidNative.SpDeviceInterfaceData
                {
                    Size = Marshal.SizeOf<HidNative.SpDeviceInterfaceData>()
                };

                if (!HidNative.SetupDiEnumDeviceInterfaces(
                        set, IntPtr.Zero, ref classGuid, index, ref interfaceData))
                {
                    break;
                }

                var path = GetInterfacePath(set, ref interfaceData);
                if (path is null)
                {
                    failures.Add(("<unknown>", "SetupDiGetDeviceInterfaceDetail failed: "
                        + Marshal.GetLastWin32Error()));
                    continue;
                }

                if (Describe(path, out var info, out var error))
                    results.Add(info!);
                else
                    failures.Add((path, error));
            }
        }
        finally
        {
            HidNative.SetupDiDestroyDeviceInfoList(set);
        }

        return (results, failures);
    }

    internal static string? GetInterfacePath(IntPtr set, ref HidNative.SpDeviceInterfaceData interfaceData)
    {
        _ = HidNative.SetupDiGetDeviceInterfaceDetail(
            set, ref interfaceData, IntPtr.Zero, 0, out var requiredSize, IntPtr.Zero);

        if (requiredSize == 0)
            return null;

        var buffer = Marshal.AllocHGlobal((int)requiredSize);
        try
        {
            // SP_DEVICE_INTERFACE_DETAIL_DATA_W: cbSize is 8 on x64 (6 on x86), path follows at offset 4.
            Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
            if (!HidNative.SetupDiGetDeviceInterfaceDetail(
                    set, ref interfaceData, buffer, requiredSize, out _, IntPtr.Zero))
            {
                return null;
            }

            return Marshal.PtrToStringUni(IntPtr.Add(buffer, 4));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public static HidDeviceInfo? Describe(string devicePath) =>
        Describe(devicePath, out var info, out _) ? info : null;

    public static bool Describe(string devicePath, out HidDeviceInfo? info, out string error)
    {
        info = null;
        var handle = Open(devicePath, HidNative.GenericRead);
        if (handle == IntPtr.Zero)
            handle = Open(devicePath, 0);
        if (handle == IntPtr.Zero)
        {
            // HID interfaces that the input stack holds open reject GENERIC_READ but still answer
            // attribute/caps queries through a zero-access handle; anything else is a real denial.
            var zero = Open(devicePath, 0);
            if (zero == IntPtr.Zero)
            {
                error = "CreateFile failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            handle = zero;
        }

        try
        {
            var attributes = new HidNative.HidAttributes { Size = Marshal.SizeOf<HidNative.HidAttributes>() };
            if (!HidNative.HidD_GetAttributes(handle, ref attributes))
            {
                error = "HidD_GetAttributes failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            if (!HidNative.HidD_GetPreparsedData(handle, out var preparsed))
            {
                error = "HidD_GetPreparsedData failed: " + Marshal.GetLastWin32Error();
                return false;
            }

            try
            {
                var capsStatus = HidNative.HidP_GetCaps(preparsed, out var caps);
                if (capsStatus != HidNative.HidpStatusSuccess)
                {
                    error = $"HidP_GetCaps failed: 0x{capsStatus:X8}";
                    return false;
                }

                var links = ReadLinkCollections(preparsed, caps.NumberLinkCollectionNodes);

                info = new HidDeviceInfo(
                    devicePath,
                    GroupKeyFor(devicePath),
                    attributes.VendorId,
                    attributes.ProductId,
                    attributes.VersionNumber,
                    HidNative.ReadStringString(handle, HidNative.StringKind.Product),
                    HidNative.ReadStringString(handle, HidNative.StringKind.Manufacturer),
                    HidNative.ReadStringString(handle, HidNative.StringKind.SerialNumber),
                    caps.UsagePage,
                    caps.Usage,
                    caps.InputReportByteLength,
                    caps.OutputReportByteLength,
                    caps.FeatureReportByteLength,
                    links);
                error = string.Empty;
                return true;
            }
            finally
            {
                HidNative.HidD_FreePreparsedData(preparsed);
            }
        }
        finally
        {
            HidNative.CloseHandle(handle);
        }
    }

    private static List<HidLinkCollection> ReadLinkCollections(IntPtr preparsed, int count)
    {
        var links = new List<HidLinkCollection>();
        if (count <= 0)
            return links;

        var nodes = new HidNative.HidpLinkCollectionNode[count];
        var length = (uint)count;
        if (HidNative.HidP_GetLinkCollectionNodes(nodes, ref length, preparsed) != HidNative.HidpStatusSuccess)
            return links;

        for (var i = 0; i < length; i++)
        {
            var node = nodes[i];
            links.Add(new HidLinkCollection(
                (ushort)i,
                node.Parent,
                node.CollectionType,
                node.LinkUsagePage,
                node.LinkUsage));
        }

        return links;
    }

    /// <summary>Device path without the trailing collection index, so sibling collections group together.</summary>
    internal static string GroupKeyFor(string devicePath)
    {
        var parts = devicePath.Split('#');
        if (parts.Length >= 2)
        {
            var id = parts[1];
            var colIndex = id.LastIndexOf("&col", StringComparison.OrdinalIgnoreCase);
            if (colIndex > 0)
                return id[..colIndex];
            return id;
        }

        return devicePath;
    }

    internal static IntPtr Open(string devicePath, uint access)
    {
        var handle = HidNative.CreateFileW(
            devicePath,
            access,
            HidNative.FileShareRead | HidNative.FileShareWrite,
            IntPtr.Zero,
            HidNative.OpenExisting,
            HidNative.FileAttributeNormal,
            IntPtr.Zero);

        // CreateFile returns INVALID_HANDLE_VALUE (-1), never zero, when it fails.
        return handle == new IntPtr(-1) ? IntPtr.Zero : handle;
    }

    /// <summary>Reads the raw HID report descriptor through IOCTL_HID_GET_REPORT_DESCRIPTOR.</summary>
    public static byte[]? TryGetReportDescriptor(string devicePath)
    {
        var handle = Open(devicePath, HidNative.GenericRead);
        if (handle == IntPtr.Zero)
            handle = Open(devicePath, 0);
        if (handle == IntPtr.Zero)
            return null;

        try
        {
            var buffer = new byte[4096];
            if (!HidNative.DeviceIoControl(
                    handle, HidNative.IoctlHidGetReportDescriptor, null, 0,
                    buffer, (uint)buffer.Length, out var returned, IntPtr.Zero))
            {
                return null;
            }

            return buffer[..(int)Math.Min(returned, (uint)buffer.Length)];
        }
        finally
        {
            HidNative.CloseHandle(handle);
        }
    }
}
