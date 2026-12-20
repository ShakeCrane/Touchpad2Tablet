using Touchpad2Tablet.Core.Hid;

namespace Touchpad2Tablet.Core.Output;

/// <summary>Describes one usable VMulti control channel and its sibling digitizer collection.</summary>
public sealed record VMultiPenChannel(
    string DevicePath,
    string DeviceGroupKey,
    string ProductName,
    ushort VendorId,
    ushort ProductId,
    int ControlOutputReportLength,
    int DigitizerInputReportLength,
    byte DigitizerReportId,
    ushort MaxCoordinate,
    ushort MaxPressure);

/// <summary>
/// Absolute pen output over the signed VMulti virtual HID device.
///
/// Verified on Windows 11 with the Microsoft-signed vmulti.sys: the control collection
/// (usage 0xFF00/0x01, report id 0x40) forwards the payload of an output report as the next HID
/// input report, and Windows routes a 10-byte digitizer report (report id 5) to an
/// EXTERNAL_PEN pointer device, producing WM_POINTER pen input at the exact absolute position
/// and moving the system cursor. Nothing here guesses from product strings or vendor ids; the
/// channel is chosen from the real HID caps of each collection.
/// </summary>
public sealed class VMultiPenOutput : IDisposable
{
    private readonly object _sync = new();
    private IHidReportWriter? _connection;
    private bool _disposed;
    private bool _inRange;
    private bool _penDown;
    private readonly byte[] _report = new byte[VMultiProtocol.ControlReportLength];
    private ushort _lastPressure;
    private sbyte _lastTiltX, _lastTiltY;
    private ushort _lastX;
    private ushort _lastY;
    private long _lastWriteTicks;

    internal VMultiPenOutput(VMultiPenChannel channel, IHidReportWriter connection)
    {
        Channel = channel;
        _connection = connection;
    }

    public VMultiPenChannel Channel { get; }

    public bool IsOpen
    {
        get
        {
            lock (_sync)
                return _connection is not null;
        }
    }

    public long LastWriteTimestamp => Interlocked.Read(ref _lastWriteTicks);

    /// <summary>Enumerates every HID group that exposes a VMulti-style pen channel.</summary>
    public static IReadOnlyList<VMultiPenChannel> FindChannels()
    {
        var (devices, _) = HidDeviceEnumerator.EnumerateDetailed();
        var channels = new List<VMultiPenChannel>();

        foreach (var group in devices.GroupBy(d => d.DeviceGroupKey))
        {
            var control = group.FirstOrDefault(d =>
                d.UsagePage == HidUsagePages.VendorDefined
                && d.Usage == 0x01
                && d.OutputReportByteLength == VMultiProtocol.ControlReportLength);

            if (control is null)
                continue;

            // The digitizer sibling proves this is a pen-capable VMulti build and tells us which
            // report id / coordinate range Windows will route pen input to.
            var digitizer = group
                .Where(d => d.UsagePage == HidUsagePages.Digitizer && d.InputReportByteLength == VMultiProtocol.DigitizerReportLength)
                .OrderByDescending(d => d.Usage)
                .FirstOrDefault();

            if (digitizer is null)
                continue;

            var reportId = digitizer.Usage switch
            {
                0x08 => VMultiProtocol.DigitizerReportId14Bit,
                _ => VMultiProtocol.DigitizerReportId
            };

            channels.Add(new VMultiPenChannel(
                control.DevicePath,
                control.DeviceGroupKey,
                control.ProductName,
                control.VendorId,
                control.ProductId,
                control.OutputReportByteLength,
                digitizer.InputReportByteLength,
                reportId,
                reportId == VMultiProtocol.DigitizerReportId14Bit
                    ? VMultiProtocol.MaxCoordinate14Bit
                    : VMultiProtocol.MaxCoordinate16Bit,
                VMultiProtocol.MaxPressure15Bit));
        }

        return channels;
    }

    /// <summary>Opens the first channel that accepts a write; reports why candidates failed.</summary>
    public static bool TryOpen(out VMultiPenOutput? output, out string detail)
    {
        output = null;
        var channels = FindChannels();
        if (channels.Count == 0)
        {
            detail = L10n.T("未找到可用的 VMulti 虚拟笔通道（需要已安装的签名 VMulti 驱动）。");
            return false;
        }

        var failures = new List<string>();
        foreach (var channel in channels)
        {
            var connection = HidDeviceConnection.TryOpen(channel.DevicePath, writable: true);
            if (connection is null)
            {
                failures.Add(L10n.F($"{channel.DeviceGroupKey}: 无法打开控制通道"));
                continue;
            }

            var candidate = new VMultiPenOutput(channel, connection);
            // A channel that cannot even write a release report is not usable; fail fast instead
            // of pretending "connected" like a bare CreateFile success would.
            var probe = VMultiProtocol.BuildPenReleaseReport(0, 0, channel.DigitizerReportId);
            if (connection.TryWriteReport(probe, out _, out var writeError))
            {
                output = candidate;
                detail = L10n.F($"已连接虚拟笔通道 {channel.ProductName} ")
                    + L10n.F($"({channel.VendorId:X4}:{channel.ProductId:X4}，报告 ID {channel.DigitizerReportId}，")
                    + L10n.F($"坐标 0-{channel.MaxCoordinate})。");
                return true;
            }

            failures.Add(L10n.F($"{channel.DeviceGroupKey}: 写入失败 {writeError}"));
            candidate.Dispose();
        }

        detail = L10n.T("检测到 VMulti 设备，但控制通道不可写：") + string.Join(L10n.T("；"), failures);
        return false;
    }

    /// <summary>Sends one absolute pen sample. Coordinates are normalised 0..1.</summary>
    public void SendPen(double normalizedX, double normalizedY, bool tipDown, ushort pressure,
        sbyte tiltX = 0, sbyte tiltY = 0) =>
        SendPenIfChanged(normalizedX, normalizedY, tipDown, pressure, tiltX, tiltY);

    /// <returns>False only when the same report is already active. Write failures still throw.</returns>
    public bool SendPenIfChanged(double normalizedX, double normalizedY, bool tipDown, ushort pressure,
        sbyte tiltX = 0, sbyte tiltY = 0)
    {
        var channel = Channel;
        var x = (ushort)Math.Round(Math.Clamp(normalizedX, 0, 1) * channel.MaxCoordinate);
        var y = (ushort)Math.Round(Math.Clamp(normalizedY, 0, 1) * channel.MaxCoordinate);

        lock (_sync)
        {
            ThrowIfDisposed();
            var connection = _connection ?? throw new InvalidOperationException(L10n.T("虚拟笔通道已关闭。"));

            if (!tipDown) pressure = 0;
            if (_inRange && _penDown == tipDown && _lastX == x && _lastY == y &&
                _lastPressure == pressure && _lastTiltX == tiltX && _lastTiltY == tiltY)
                return false;

            VMultiProtocol.FillPenReport(_report, x, y, true, tipDown, pressure, tiltX, tiltY, channel.DigitizerReportId);

            if (!connection.TryWriteReport(_report, out _, out var error))
                throw new IOException(L10n.T("虚拟笔写入失败：") + error);

            _lastPressure = pressure;
            _lastTiltX = tiltX;
            _lastTiltY = tiltY;
            _lastX = x;
            _lastY = y;
            _inRange = true;
            _penDown = tipDown;
            Interlocked.Exchange(ref _lastWriteTicks, Environment.TickCount64);
            return true;
        }
    }

    /// <summary>Lifts the pen and leaves it out of range. Safe to call repeatedly.</summary>
    public void Release()
    {
        lock (_sync)
        {
            if (_disposed || _connection is null || !_inRange)
                return;

            try
            {
                VMultiProtocol.FillPenReport(_report, _lastX, _lastY, false, false, 0, 0, 0, Channel.DigitizerReportId);
                if (_connection.TryWriteReport(_report, out _, out _)) _inRange = false;
            }
            catch
            {
                // Releasing must never throw; the caller is usually a shutdown path.
            }

            if (!_inRange) _penDown = false;
        }
    }

    /// <summary>Closes the channel so the next activation re-opens and re-verifies it.</summary>
    public void Disconnect()
    {
        lock (_sync)
        {
            Release();
            _connection?.Dispose();
            _connection = null;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            Release();
            _disposed = true;
            _connection?.Dispose();
            _connection = null;
        }
    }
}
