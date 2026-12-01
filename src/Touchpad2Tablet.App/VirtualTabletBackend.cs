using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.App;

/// <summary>
/// The optional second output backend: a virtual HID pen tablet that Windows enumerates as real USB
/// hardware through the signed USB/IP client driver. It exists because osu!lazer's embedded
/// OpenTabletDriver only offers the in-game tablet area/offset/rotation/pressure settings when it
/// recognises a device from its own configuration list.
///
/// Safety rules, learned the hard way while developing it:
///   * the device is attached only while this software is actually working, and detached the moment
///     it stops, so the desktop never sees a virtual pen;
///   * the pen is released (out of range, no pressure) before detaching, so nothing stays pressed;
///   * every failure path detaches and stops the server, and the caller falls back to VMulti.
/// </summary>
internal sealed class VirtualTabletBackend : IDisposable
{
    private const string BusId = "1-1";
    private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(6);

    private UsbIpServer? _server;
    private int _port;
    private bool _disposed;

    /// <summary>Human readable state for the window and the log.</summary>
    public string Detail { get; private set; } = "未启动";

    /// <summary>True while the server is running and the device is attached.</summary>
    public bool IsRunning => _server is not null && _port != 0;

    /// <summary>Path of the USB/IP client, or null when the signed driver is not installed.</summary>
    public static string? ClientPath
    {
        get
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "USBip", "usbip.exe")
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                    return candidate;
            }

            return null;
        }
    }

    /// <summary>True when the signed USB/IP client and its driver are both usable right now.</summary>
    public static bool TryCheckDriver(out string detail)
    {
        var client = ClientPath;
        if (client is null)
        {
            detail = "未安装虚拟数位板驱动（usbip-win2）。安装后可让 osu!lazer 的 Tablet 设置识别设备。";
            return false;
        }

        try
        {
            // "port" talks to the driver; it fails fast when the driver is not running.
            var (exitCode, output) = RunClient(client, "port", TimeSpan.FromSeconds(8));
            if (exitCode != 0)
            {
                detail = "虚拟数位板驱动未运行：" + output.Trim();
                return false;
            }

            detail = "虚拟数位板驱动可用。";
            return true;
        }
        catch (Exception ex)
        {
            detail = "无法检查虚拟数位板驱动：" + ex.Message;
            return false;
        }
    }

    /// <summary>
    /// Starts the server and attaches the device, waiting until Windows really has the HID
    /// collection. Returns false with a reason in <see cref="Detail"/> when anything fails.
    /// </summary>
    public bool Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
            return true;

        var client = ClientPath;
        if (client is null)
        {
            Detail = "未安装 usbip-win2，无法使用虚拟数位板后端。";
            return false;
        }

        try
        {
            var server = new UsbIpServer();
            server.Start();
            _server = server;

            // Out of range until the first real frame arrives.
            server.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);

            var (exitCode, output) = RunClient(
                client, $"attach -r 127.0.0.1 -b {BusId} -t", TimeSpan.FromSeconds(20));
            var match = Regex.Match(output, @"\b(\d{1,3})\b");
            if (exitCode != 0 || !match.Success || !int.TryParse(match.Groups[1].Value, out var port))
            {
                Detail = "attach 失败：" + (output.Trim() is { Length: > 0 } text ? text : $"exit {exitCode}");
                Stop();
                return false;
            }

            _port = port;
            if (!WaitForDevice())
            {
                Detail = "设备已 attach，但 Windows 未在超时前出现该 HID 集合。";
                Stop();
                return false;
            }

            Detail = $"已连接虚拟数位板（端口 {_port}，{TabletDescriptors.VendorId:X4}:{TabletDescriptors.ProductId:X4}）。";
            return true;
        }
        catch (Exception ex)
        {
            Detail = "启动虚拟数位板失败：" + ex.Message;
            Stop();
            return false;
        }
    }

    /// <summary>Publishes one frame. Coordinates are device units of the virtual tablet.</summary>
    public void Publish(ushort x, ushort y, bool tipDown, ushort pressure)
    {
        _server?.State.Publish(x, y, tipDown, pressure);
    }

    /// <summary>Lifts the pen so no button stays pressed while the device is still attached.</summary>
    public void Release()
    {
        _server?.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);
    }

    /// <summary>Detaches the device and stops the server. Safe to call repeatedly.</summary>
    public void Stop()
    {
        var server = _server;
        _server = null;

        try
        {
            Release();
            if (_port != 0 && ClientPath is { } client)
                RunClient(client, $"detach -p {_port}", TimeSpan.FromSeconds(8));
        }
        catch
        {
            // A failed detach must never keep the rest of the shutdown from running.
        }

        _port = 0;
        if (server is not null)
        {
            try
            {
                server.StopAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignore: the listener is gone either way.
            }

            try
            {
                server.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignore: nothing else references it.
            }
        }
    }

    /// <summary>Waits until the HID collection with our identity shows up in Windows.</summary>
    private static bool WaitForDevice()
    {
        var deadline = DateTime.UtcNow + AttachTimeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                var present = HidDeviceEnumerator.Enumerate().Any(d =>
                    d.VendorId == TabletDescriptors.VendorId
                    && d.ProductId == TabletDescriptors.ProductId
                    && d.InputReportByteLength == TabletPenReport.Length);
                if (present)
                    return true;
            }
            catch
            {
                // Enumeration can fail while the device is being created; retry.
            }

            Thread.Sleep(120);
        }

        return false;
    }

    private static (int ExitCode, string Output) RunClient(string client, string arguments, TimeSpan timeout)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(client, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        if (!process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            try { process.Kill(entireProcessTree: true); } catch { }
            return (-1, output + " (timeout)");
        }

        return (process.ExitCode, output);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Stop();
    }
}
