using HidSharp;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;

namespace Touchpad2Tablet.App;

/// <summary>
/// Minimal VMulti control-channel writer. VMulti's control report wraps the
/// digitizer report so Windows receives absolute pen coordinates instead of mouse deltas.
/// </summary>
internal sealed class VMultiOutputDevice : IDisposable
{
    private const int VendorId = 0x00FF;
    private const int ProductId = 0xBACC;
    private const int ControlInputReportLength = 33;
    private const int ControlOutputReportLength = 65;
    // Match the control HID collection by its PnP parent, not generic VID/PID.
    private static readonly string[] ExpectedRootHardwareIds =
        { @"pentablet\hid", @"huion\tablethid" };
    private const byte ControlReportId = 0x40;
    private const byte DigitizerReportId = 0x05;
    private const byte TipSwitch = 0x01;
    private const byte InRange = 0x02;

    private readonly object _sync = new();
    private readonly HidStream _stream;
    private readonly byte[] _report = new byte[ControlOutputReportLength];
    private bool _disposed;
    private bool _penDown;
    private bool _hasPosition;
    private ushort _lastX;
    private ushort _lastY;

    private VMultiOutputDevice(HidStream stream) => _stream = stream;

    public static bool IsPresent(out string detail)
    {
        try
        {
            var found = DeviceList.Local.GetHidDevices(VendorId, ProductId)
                .Any(IsControlChannel);
            detail = found
                ? "检测到兼容 VMulti 虚拟 HID 控制通道。"
                : "未检测到兼容 VMulti 虚拟 HID 控制通道。";
            return found;
        }
        catch (Exception ex)
        {
            detail = "检测 VMulti 设备失败：" + ex.Message;
            return false;
        }
    }

    public static bool TryOpen(out VMultiOutputDevice? output, out string detail)
    {
        output = null;
        try
        {
            var devices = DeviceList.Local.GetHidDevices(VendorId, ProductId)
                .Where(IsControlChannel)
                .ToArray();

            if (devices.Length == 0)
            {
                detail = "未检测到兼容 VMulti 设备（VID 00FF / PID BACC）。";
                return false;
            }

            foreach (var device in devices)
            {
                try
                {
                    if (device.TryOpen(out var stream) && stream is not null)
                    {
                        output = new VMultiOutputDevice(stream);
                        detail = "兼容 VMulti 虚拟笔输出已连接。";
                        return true;
                    }
                }
                catch
                {
                    // Try another matching control interface if one is present.
                }
            }

            detail = "检测到 VMulti 设备，但无法打开控制通道。";
            return false;
        }
        catch (Exception ex)
        {
            detail = "连接 VMulti 失败：" + ex.Message;
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public int Size;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    private static readonly Guid HidInterfaceClassGuid =
        new("4d1e55b2-f16f-11cf-88cb-001111000030");

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(
        ref Guid classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiOpenDeviceInterface(
        IntPtr deviceInfoSet, string devicePath, uint flags,
        ref SpDeviceInterfaceData interfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(
        IntPtr deviceInfoSet, ref SpDeviceInterfaceData interfaceData,
        IntPtr detailData, uint detailDataSize, out uint requiredSize,
        ref SpDevinfoData deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_Parent(
        out uint parentDevInst, uint devInst, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Get_Device_ID(
        uint devInst, StringBuilder buffer, int bufferLength, uint flags);

    private static bool IsExpectedRootDevice(HidDevice device)
    {
        var classGuid = HidInterfaceClassGuid;
        var deviceInfoSet = SetupDiGetClassDevs(
            ref classGuid, null, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE

        if (deviceInfoSet == new IntPtr(-1))
            return false;

        try
        {
            var interfaceData = new SpDeviceInterfaceData
            {
                Size = Marshal.SizeOf<SpDeviceInterfaceData>()
            };

            if (!SetupDiOpenDeviceInterface(
                    deviceInfoSet, device.DevicePath, 0, ref interfaceData))
                return false;

            var deviceInfoData = new SpDevinfoData
            {
                Size = Marshal.SizeOf<SpDevinfoData>()
            };

            _ = SetupDiGetDeviceInterfaceDetail(
                deviceInfoSet, ref interfaceData, IntPtr.Zero, 0,
                out var requiredSize, ref deviceInfoData);

            if (requiredSize == 0)
                return false;

            var detailBuffer = Marshal.AllocHGlobal((int)requiredSize);
            try
            {
                // SP_DEVICE_INTERFACE_DETAIL_DATA_W has a 6-byte x86 or
                // 8-byte x64 cbSize, while DevicePath begins at byte offset 4.
                Marshal.WriteInt32(detailBuffer, IntPtr.Size == 8 ? 8 : 6);
                deviceInfoData = new SpDevinfoData
                {
                    Size = Marshal.SizeOf<SpDevinfoData>()
                };

                if (!SetupDiGetDeviceInterfaceDetail(
                        deviceInfoSet, ref interfaceData, detailBuffer,
                        requiredSize, out _, ref deviceInfoData))
                    return false;

                if (CM_Get_Parent(
                        out var parentDevInst, deviceInfoData.DevInst, 0) != 0)
                    return false;

                var parentId = new StringBuilder(512);
                if (CM_Get_Device_ID(
                        parentDevInst, parentId, parentId.Capacity, 0) != 0)
                    return false;

                using var parentKey = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Enum\" + parentId);

                var hardwareIds = parentKey?.GetValue("HardwareID") as string[];
                return hardwareIds?.Any(id => ExpectedRootHardwareIds.Contains(id, StringComparer.OrdinalIgnoreCase)) == true;
            }
            finally
            {
                Marshal.FreeHGlobal(detailBuffer);
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }
    }
    private static bool IsControlChannel(HidDevice device)
    {
        try
        {
            return device.VendorID == VendorId
                && device.ProductID == ProductId
                && IsExpectedRootDevice(device)
                && device.GetMaxInputReportLength() == ControlInputReportLength
                && device.GetMaxOutputReportLength() == ControlOutputReportLength;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Sends an absolute digitizer report. Touchpad contact is represented as
    /// Tip Switch + In Range; the Precision Touchpad does not expose pen pressure.
    /// </summary>
    public void SendPen(ushort x, ushort y)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_hasPosition && _penDown && _lastX == x && _lastY == y)
                return;

            WriteDigitizerReport(x, y, TipSwitch | InRange);
            _lastX = x;
            _lastY = y;
            _hasPosition = true;
            _penDown = true;
        }
    }

    public void Release()
    {
        lock (_sync)
        {
            if (_disposed || !_penDown)
                return;

            WriteDigitizerReport(_lastX, _lastY, 0);
            _penDown = false;
        }
    }

    private void WriteDigitizerReport(ushort x, ushort y, byte status)
    {
        Array.Clear(_report, 0, _report.Length);

        // VMulti control report: Report ID 0x40, followed by the six-byte
        // digitizer payload (Report ID, status, X, Y).
        _report[0] = ControlReportId;
        _report[1] = 6;
        _report[2] = DigitizerReportId;
        _report[3] = status;
        _report[4] = (byte)(x & 0xFF);
        _report[5] = (byte)(x >> 8);
        _report[6] = (byte)(y & 0xFF);
        _report[7] = (byte)(y >> 8);

        _stream.Write(_report);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(VMultiOutputDevice));
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            try
            {
                if (_penDown)
                    WriteDigitizerReport(_lastX, _lastY, 0);
            }
            catch
            {
                // Device removal must not prevent application shutdown.
            }

            _penDown = false;
            _disposed = true;
            _stream.Dispose();
        }
    }
}
