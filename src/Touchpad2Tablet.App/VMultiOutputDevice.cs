using HidSharp;

namespace Touchpad2Tablet.App;

/// <summary>
/// Minimal VMulti control-channel writer. VMulti's control report wraps the
/// digitizer report so Windows receives absolute pen coordinates instead of mouse deltas.
/// </summary>
internal sealed class VMultiOutputDevice : IDisposable
{
    private const int VendorId = 0x00FF;
    private const int ProductId = 0xBACC;
    private const int ControlReportLength = 65;
    // The driver package managed by this app installs the "pentablet\hid" root device.
    // Do not mistake older vendor forks (for example HUION's "huion\tablethid")
    // for the official VMulti control channel just because they reuse VID/PID/report sizes.
    private const string ExpectedDevicePathToken = "PENTABLET";
    private const byte ControlReportId = 0x40;
    private const byte DigitizerReportId = 0x05;
    private const byte TipSwitch = 0x01;
    private const byte InRange = 0x02;

    private readonly object _sync = new();
    private readonly HidStream _stream;
    private readonly byte[] _report = new byte[ControlReportLength];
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
                ? "检测到标准 VMulti 虚拟 HID 控制通道。"
                : "未检测到标准 VMulti 虚拟 HID 控制通道。";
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
                detail = "未检测到标准 VMulti 设备（VID 00FF / PID BACC）。";
                return false;
            }

            foreach (var device in devices)
            {
                try
                {
                    if (device.TryOpen(out var stream) && stream is not null)
                    {
                        output = new VMultiOutputDevice(stream);
                        detail = "标准 VMulti 虚拟笔输出已连接。";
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

    private static bool IsControlChannel(HidDevice device)
    {
        try
        {
            return device.VendorID == VendorId
                && device.ProductID == ProductId
                && device.DevicePath.Contains(ExpectedDevicePathToken, StringComparison.OrdinalIgnoreCase)
                && device.GetMaxInputReportLength() == ControlReportLength
                && device.GetMaxOutputReportLength() == ControlReportLength;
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
