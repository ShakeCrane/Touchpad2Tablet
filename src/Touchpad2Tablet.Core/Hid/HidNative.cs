using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Core.Hid;

/// <summary>
/// Minimal, dependency-free Win32 HID/SetupAPI surface.
/// All calls are read-only unless a caller explicitly opens a write handle.
/// </summary>
internal static class HidNative
{
    internal static readonly Guid HidInterfaceClassGuid = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    internal const uint DigcfPresent = 0x00000002;
    internal const uint DigcfDeviceInterface = 0x00000010;

    internal const uint GenericRead = 0x80000000;
    internal const uint GenericWrite = 0x40000000;
    internal const uint FileShareRead = 0x00000001;
    internal const uint FileShareWrite = 0x00000002;
    internal const uint OpenExisting = 3;
    internal const uint FileAttributeNormal = 0x00000080;
    internal const uint FileFlagOverlapped = 0x40000000;

    internal const int ErrorNoMoreItems = 259;

    internal const int HidpStatusSuccess = 0x00110000;
    internal const int HidpStatusBufferTooSmall = 0x00110003;

    internal const int HidpInput = 0;
    internal const int HidpOutput = 1;
    internal const int HidpFeature = 2;

    internal const uint IoctlHidGetReportDescriptor = 0x000B0001;
    internal const uint IoctlHidSetFeature = 0x000B0011;
    internal const uint IoctlHidGetFeature = 0x000B0012;

    internal const ushort UsagePageDigitizer = 0x0D;
    internal const ushort UsageDigitizerTouchPad = 0x05;
    internal const ushort UsageDigitizerTouchScreen = 0x04;
    internal const ushort UsageDigitizerPen = 0x02;
    internal const ushort UsagePageGenericDesktop = 0x01;
    internal const ushort UsagePageVendorDefined = 0xFF00;

    [StructLayout(LayoutKind.Sequential)]
    internal struct SpDeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SpDevinfoData
    {
        public int Size;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HidAttributes
    {
        public int Size;
        public ushort VendorId;
        public ushort ProductId;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct HidpCaps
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

    /// <summary>
    /// HIDP_LINK_COLLECTION_NODE:
    /// USAGE LinkUsage; USAGE LinkUsagePage; USHORT Parent; USHORT NumberOfChildren;
    /// USHORT NextSibling; USHORT FirstChild; ULONG CollectionType:8, IsAlias:1, Reserved:23;
    /// PVOID UserContext;
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct HidpLinkCollectionNode
    {
        public ushort LinkUsage;
        public ushort LinkUsagePage;
        public ushort Parent;
        public ushort NumberOfChildren;
        public ushort NextSibling;
        public ushort FirstChild;
        public uint Flags;
        public IntPtr UserContext;

        public int CollectionType => (int)(Flags & 0xFF);
    }

    internal const int LinkCollectionTypeInput = 0;
    internal const int LinkCollectionTypeOutput = 1;
    internal const int LinkCollectionTypeFeature = 2;
    internal const int LinkCollectionTypePhysical = 3;
    internal const int LinkCollectionTypeApplication = 4;
    internal const int LinkCollectionTypeLogical = 5;

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiEnumDeviceInterfaces(
        IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid,
        uint memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData,
        IntPtr deviceInterfaceDetailData, uint deviceInterfaceDetailDataSize,
        out uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiGetDeviceRegistryProperty(
        IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, uint property,
        out uint propertyRegDataType, byte[]? propertyBuffer,
        uint propertyBufferSize, out uint requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern IntPtr CreateFileW(
        string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DeviceIoControl(
        IntPtr device, uint ioControlCode, byte[]? inBuffer, uint inBufferSize,
        byte[]? outBuffer, uint outBufferSize, out uint bytesReturned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool WriteFile(
        IntPtr file, byte[] buffer, uint numberOfBytesToWrite,
        out uint numberOfBytesWritten, IntPtr overlapped);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_SetFeature(IntPtr device, byte[] reportBuffer, uint reportBufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetFeature(IntPtr device, byte[] reportBuffer, uint reportBufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetAttributes(IntPtr device, ref HidAttributes attributes);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetProductString(IntPtr device, byte[] buffer, uint bufferLength);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetManufacturerString(IntPtr device, byte[] buffer, uint bufferLength);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetSerialNumberString(IntPtr device, byte[] buffer, uint bufferLength);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_GetPreparsedData(IntPtr device, out IntPtr preparsedData);

    [DllImport("hid.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll")]
    internal static extern int HidP_GetCaps(IntPtr preparsedData, out HidpCaps capabilities);

    [DllImport("hid.dll")]
    internal static extern int HidP_GetLinkCollectionNodes(
        [Out] HidpLinkCollectionNode[] linkCollectionNodes, ref uint linkCollectionNodeCount,
        IntPtr preparsedData);

    [DllImport("hid.dll")]
    internal static extern int HidP_GetUsages(
        int reportType, ushort usagePage, ushort linkCollection,
        [Out] ushort[] usageList, ref uint usageLength, IntPtr preparsedData,
        byte[] report, uint reportLength);

    [DllImport("hid.dll")]
    internal static extern int HidP_GetUsageValue(
        int reportType, ushort usagePage, ushort linkCollection, ushort usage,
        out uint usageValue, IntPtr preparsedData, byte[] report, uint reportLength);

    [DllImport("hid.dll")]
    internal static extern int HidP_GetValueCaps(
        int reportType, [Out] byte[] valueCaps, ref ushort valueCapsLength, IntPtr preparsedData);

    internal static string ReadStringString(IntPtr device, StringKind kind)
    {
        var buffer = new byte[512];
        var ok = kind switch
        {
            StringKind.Product => HidD_GetProductString(device, buffer, (uint)buffer.Length),
            StringKind.Manufacturer => HidD_GetManufacturerString(device, buffer, (uint)buffer.Length),
            _ => HidD_GetSerialNumberString(device, buffer, (uint)buffer.Length)
        };

        if (!ok)
            return string.Empty;

        var text = System.Text.Encoding.Unicode.GetString(buffer);
        var terminator = text.IndexOf('\0');
        return terminator >= 0 ? text[..terminator] : text;
    }

    internal enum StringKind
    {
        Product,
        Manufacturer,
        SerialNumber
    }
}
