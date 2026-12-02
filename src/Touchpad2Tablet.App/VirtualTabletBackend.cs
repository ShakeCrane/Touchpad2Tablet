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

    // Kept short on purpose: these calls run on the UI thread while capture starts, so a slow or
    // wedged driver must not freeze the window for long.
    private static readonly TimeSpan AttachTimeout = TimeSpan.FromSeconds(3);

    private UsbIpServer? _server;
    private int _port;
    private bool _disposed;

    /// <summary>Human readable state for the window and the log.</summary>
    public string Detail { get; private set; } = "未启动";

    /// <summary>
    /// True while the server is running, the device is attached and the USB/IP client still holds
    /// its session socket. The socket check is what notices a detach that happened underneath us.
    /// </summary>
    public bool IsRunning => _server is { HasClient: true } && _port != 0;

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
            if (_server is { } stale)
            {
                // A previous attempt left a listener behind; drop it before binding again.
                try { stale.StopAsync().GetAwaiter().GetResult(); } catch { }
                try { stale.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
                _server = null;
            }

            var server = new UsbIpServer();
            server.Start();
            _server = server;

            // Out of range until the first real frame arrives.
            server.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);

            var (exitCode, output) = RunClient(
                client, $"attach -r 127.0.0.1 -b {BusId} -t", TimeSpan.FromSeconds(8));
            if (exitCode != 0 || !TryParseAttachedPort(output, out var port))
            {
                // The CLI can have attached the device before failing or timing out, and then we do
                // not know its port. Look it up by identity so no phantom pen stays in the system.
                TryDetachOurDevice(client);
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

    /// <summary>
    /// Lifts the tip but keeps the pen in range at its last position. Games that hand the cursor back to
    /// their mouse handler as soon as a pen leaves range would otherwise snap the crosshair back to the
    /// physical mouse the moment the finger is lifted.
    /// </summary>
    public void Hover(ushort x, ushort y)
    {
        _server?.State.Publish(x, y, tipDown: false, pressure: 0, inRange: true);
    }

    /// <summary>Takes the pen out of range, so nothing stays pressed when the device is detached.</summary>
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
            // Release through the captured reference: _server is already null, so calling Release()
            // here would silently publish nothing and leave a button pressed on a live device.
            server?.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);
            if (ClientPath is { } client)
            {
                if (_port != 0)
                {
                    RunClient(client, $"detach -p {_port}", TimeSpan.FromSeconds(4));
                }
                else
                {
                    // The port was never recorded (attach failed or its output was unparseable), but
                    // the driver may still hold our device: detach it by identity.
                    TryDetachOurDevice(client);
                }
            }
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

    /// <summary>
    /// Detaches every imported port that reports our virtual tablet identity. Used when the attached
    /// port is unknown, so a failed attach can never leave the pen mounted behind a dead server.
    /// </summary>
    private static void TryDetachOurDevice(string client)
    {
        try
        {
            var (exitCode, output) = RunClient(client, "port", TimeSpan.FromSeconds(8));
            if (exitCode != 0)
                return;

            var identity = $"{TabletDescriptors.VendorId:x4}:{TabletDescriptors.ProductId:x4}";
            foreach (var block in output.Split("Port ", StringSplitOptions.RemoveEmptyEntries))
            {
                if (!block.Contains(identity, StringComparison.OrdinalIgnoreCase))
                    continue;

                var digits = new string(block.TakeWhile(char.IsAsciiDigit).ToArray());
                if (digits.Length is > 0 and <= 3 && int.TryParse(digits, out var port) && port > 0)
                    RunClient(client, $"detach -p {port}", TimeSpan.FromSeconds(4));
            }
        }
        catch
        {
            // Best effort: this runs on shutdown paths where throwing would hide the real failure.
        }
    }

    /// <summary>
    /// Reads the port number out of `usbip attach` output. The client prints the port on its own line,
    /// so taking the first number anywhere would happily return part of a version string.
    /// </summary>
    internal static bool TryParseAttachedPort(string output, out int port)
    {
        foreach (var raw in output.Split('\n').Reverse())
        {
            var line = raw.Trim();
            if (line.Length is > 0 and <= 3
                && line.All(char.IsAsciiDigit)
                && int.TryParse(line, out var parsed)
                && parsed > 0)
            {
                port = parsed;
                return true;
            }
        }

        port = 0;
        return false;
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

        var started = Stopwatch.StartNew();
        process.Start();

        // Read both pipes concurrently: draining stdout first deadlocks as soon as the child fills
        // stderr, and the timeout could never fire because ReadToEnd blocks first.
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();

        var finished = process.WaitForExit((int)timeout.TotalMilliseconds);
        if (!finished)
        {
            try { process.Kill(entireProcessTree: true); } catch { }
        }

        // Never block on a pipe a killed child (or its grandchild) may still hold: give the readers a
        // short grace period and take whatever arrived.
        var grace = TimeSpan.FromSeconds(1);
        Task.WaitAll(new Task[] { stdout, stderr }, grace);

        var output = (stdout.IsCompletedSuccessfully ? stdout.Result : string.Empty)
            + (stderr.IsCompletedSuccessfully ? stderr.Result : string.Empty);
        if (!finished)
            return (-1, output + " (timeout after " + timeout.TotalSeconds.ToString("0") + "s)");

        if (started.ElapsedMilliseconds > 800)
            AppLog.Write($"usbip {arguments.Split(' ')[0]} took {started.ElapsedMilliseconds} ms (UI thread blocked for that long)");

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
