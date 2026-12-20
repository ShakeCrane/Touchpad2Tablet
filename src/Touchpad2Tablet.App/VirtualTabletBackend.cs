using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.VirtualTablet;
using Touchpad2Tablet.Core.Diagnostics;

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
    public string Detail { get; private set; } = L10n.T("未启动");

    /// <summary>
    /// True while the server is running, the device is attached and the USB/IP client still holds
    /// its session socket. The socket check is what notices a detach that happened underneath us.
    /// </summary>
    public bool IsRunning => _server is { HasClient: true } && _port != 0;

    /// <summary>
    /// Samples the client did not read in time. Non-zero means the game stopped draining, which looks like
    /// "the pen jumps" from the outside and is invisible everywhere else.
    /// </summary>
    public long DroppedCount => _server?.State.DroppedCount ?? 0;

    private static bool _clientPathResolved;
    private static string? _clientPath;

    /// <summary>
    /// Drops the cached answer. Called after an install (or a removal), where the filesystem just changed underneath.
    /// </summary>
    /// <summary>
    /// Forgets a verdict taken about an earlier driver. Called after a successful install: the question was about the
    /// broken one, and keeping the answer made the first screen demand an install that had already happened.
    /// </summary>
    public static void MarkInstallIncomplete() => DriverUnresponsive = ClientInstalled;

    public static bool VerifyInstallation()
    {
        var ok = TryCheckDriver(out _);
        DriverUnresponsive = !ok && ClientInstalled;
        return ok;
    }

    public static void ClearDriverVerdict() => DriverUnresponsive = false;

    public static void ForgetClientPath()
    {
        _clientPathResolved = false;
        _clientPath = null;
    }

    /// <summary>
    /// Path of the USB/IP client, or null when the signed driver is not installed.
    ///
    /// The T2T_USBIP_PATH environment variable overrides the search when it is set: portable layouts and
    /// custom driver locations exist, and a user should not have to move files into Program Files just to be
    /// found. When the variable points at nothing, the app behaves exactly like "driver not installed".
    /// </summary>
    /// <summary>
    /// True when the driver's files exist but the client did not answer a plain question. The first step card and the
    /// checklist use this to offer the repair instead of insisting everything is fine.
    /// </summary>
    public static bool DriverUnresponsive { get; private set; }
    public static bool ClientInstalled => ClientPath is not null;

    public static string? ClientPath
    {
        get
        {
            // Cached: the live hint asks for this several times every two seconds, and each answer used to cost an
            // environment read plus two file probes on the UI thread. Installation and removal call ForgetClientPath.
            if (_clientPathResolved)
                return _clientPath;

            var overridePath = Environment.GetEnvironmentVariable("T2T_USBIP_PATH");
            var resolved = !string.IsNullOrWhiteSpace(overridePath)
                ? (File.Exists(overridePath) ? overridePath : null)
                : null;

            if (resolved is null)
            {
                var candidates = new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "USBip", "usbip.exe")
                };

                foreach (var candidate in candidates)
                {
                    if (File.Exists(candidate))
                    {
                        resolved = candidate;
                        break;
                    }
                }
            }

            _clientPath = resolved;
            _clientPathResolved = true;
            return resolved;
        }
    }

    /// <summary>True when the signed USB/IP client and its driver are both usable right now.</summary>
    public static bool TryCheckDriver(out string detail)
    {
        var client = ClientPath;
        if (client is null)
        {
            detail = L10n.T("未安装虚拟数位板驱动（usbip-win2）。安装后可让 osu!lazer 的 Tablet 设置识别设备。");
            return false;
        }

        try
        {
            // "port" talks to the driver; it fails fast when the driver is not running.
            var (exitCode, output) = RunClient(client, "port", TimeSpan.FromSeconds(8));
            if (exitCode != 0)
            {
                detail = L10n.T("虚拟数位板驱动未运行：") + output.Trim();
                return false;
            }

            detail = L10n.T("虚拟数位板驱动可用。");
            return true;
        }
        catch (Exception ex)
        {
            detail = L10n.T("无法检查虚拟数位板驱动：") + LogSafeException.Describe(ex);
            return false;
        }
    }

    /// <summary>
    /// Starts the server and attaches the device, waiting until Windows really has the HID
    /// collection. Returns false with a reason in <see cref="Detail"/> when anything fails.
    /// </summary>
    /// <summary>Serialises attach/detach across instances: the USB/IP server binds a fixed port.</summary>
    private static readonly SemaphoreSlim StartGate = new(1, 1);

    public bool Start()
    {
        // One start at a time. Without this, a second Start() during an in-flight attach binds the same
        // fixed port, fails, and its failure path detaches the device the first attempt had just mounted.
        // Bounded: a wedged attach must not make every later start wait for ever. Only background threads
        // call Start(), so waiting here can never freeze the window.
        if (!StartGate.Wait(TimeSpan.FromSeconds(20)))
        {
            Detail = L10n.T("上一次虚拟数位板连上还没结束，本次跳过。");
            return false;
        }

        try
        {
            return StartCore();
        }
        finally
        {
            StartGate.Release();
        }
    }

    private bool StartCore()
    {
        // A stop queued moments ago may still be detaching this device. Wait for it and, if it does not
        // finish, refuse to attach: a late "detach -p N" would tear down the device we just mounted,
        // because the port number gets reused.
        if (!WaitForShutdown(TimeSpan.FromSeconds(8)))
        {
            Detail = L10n.T("上一次卸载还没完成，本次不连上虚拟数位板（避免端口号复用把新设备拆掉）。");
            return false;
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsRunning)
            return true;

        var client = ClientPath;
        if (client is null)
        {
            Detail = L10n.T("未安装 usbip-win2，无法使用虚拟数位板。");
            return false;
        }

        try
        {
            if (_server is { } stale)
            {
                // A previous attempt left a listener behind; drop it before binding again.
                // Blocking here is deliberate: StartCore always runs on the pool (the app logs "starting on a
                // background thread"), so there is no UI thread to deadlock, and returning before the old
                // listener is released would let two servers race over the fixed port.
                try { stale.StopAsync().GetAwaiter().GetResult(); } catch { }
                try { stale.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
                _server = null;
            }

            var server = new UsbIpServer();
            var serverBound = false;
            try
            {
                server.Start();
                serverBound = true;
            }
            catch
            {
                serverBound = false;

                // Start() can fail halfway (the port is taken by a half-dead listener, for example). The instance
                // then owns a cancellation source and a listening socket that nobody would ever release.
                try { server.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }

                throw;
            }

            _server = server;

            // Out of range until the first real frame arrives.
            server.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);

            var (exitCode, output) = RunClient(
                client, $"attach -r 127.0.0.1 -b {BusId} -t", TimeSpan.FromSeconds(8));
            if (exitCode != 0 || !TryParseAttachedPort(output, out var port))
            {
                // The CLI can have attached the device before failing or timing out, and then we do not
                // know its port. Look it up by identity so no phantom pen stays in the system - but only
                // when this attempt really created the server: if binding failed (another instance owns the
                // port) the mounted device belongs to that instance, not to us.
                if (serverBound)
                    TryDetachOurDevice(client);
                Detail = L10n.T("attach 失败：") + (output.Trim() is { Length: > 0 } text ? text : $"exit {exitCode}");
                Stop();
                return false;
            }

            _port = port;
            if (!WaitForDevice())
            {
                Detail = L10n.T("设备已 attach，但 Windows 未在超时前出现该 HID 集合。");
                Stop();
                return false;
            }

            Detail = L10n.F($"已连接虚拟数位板（端口 {_port}，{TabletDescriptors.VendorId:X4}:{TabletDescriptors.ProductId:X4}）。");
            return true;
        }
        catch (Exception ex)
        {
            // The message alone is not enough to fix anything: keep the type, and put the whole trace in the log
            // where a maintainer can actually see which call went wrong.
            Detail = L10n.F($"启动虚拟数位板失败：{ex.GetType().Name}: {LogSafeException.Describe(ex)}");
            AppLog.Write("virtual tablet start failed: " + LogSafeException.Describe(ex));
            Stop();
            return false;
        }
    }

    /// <summary>Publishes one frame. Coordinates are device units of the virtual tablet.</summary>
    public bool Publish(ushort x, ushort y, bool tipDown, ushort pressure)
    {
        var server = _server;
        if (server == null) return false;
        server.State.Publish(x, y, tipDown, pressure);
        return true;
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

    private static readonly SemaphoreSlim ShutdownGate = new(1, 1);
    private static Task _lastShutdown = Task.CompletedTask;

    /// <summary>
    /// Detaches the device and stops the server. Safe to call repeatedly.
    ///
    /// Talking to the USB/IP driver costs between half a second and several seconds on a busy machine, and
    /// this is called from the UI thread when a whitelisted game loses focus. Doing it inline froze the
    /// window for 1.4 s in the field, so the local state is released immediately and the driver work is
    /// queued; <see cref="WaitForShutdown"/> lets the next attach wait for it instead.
    /// </summary>
    public void Stop()
    {
        var server = _server;
        var port = _port;
        var client = ClientPath;

        // Idempotent: Dispose() calls Stop() again after the session already shut down, and the second call
        // used to queue an identity detach (up to 8 s) right behind the first one, which then made the next
        // attach bail out with "the previous detach has not finished".
        if (server is null && port == 0)
            return;

        _server = null;
        _port = 0;

        try
        {
            // Release through the captured reference: _server is already null, so calling Release()
            // here would silently publish nothing and leave a button pressed on a live device.
            server?.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);
        }
        catch
        {
            // A failed detach must never keep the rest of the shutdown from running.
        }

        QueueShutdown(server, client, port);
    }

    /// <summary>
    /// Runs the driver-facing half of a shutdown off the calling thread, chained so two stops cannot race
    /// over the same device and the next attach can wait for the last one.
    /// </summary>
    private static void QueueShutdown(UsbIpServer? server, string? client, int port)
    {
        var previous = _lastShutdown;
        _lastShutdown = Task.Run(async () =>
        {
            try
            {
                await previous.ConfigureAwait(false);
            }
            catch
            {
                // A previous shutdown that failed must not stop this one.
            }

            await ShutdownGate.WaitAsync().ConfigureAwait(false);
            try
            {
                // The driver call gets its own guard: if usbip.exe has been uninstalled or renamed, the
                // listener below must still be released, otherwise port 3240 stays taken for the whole
                // process lifetime and every later start fails with no explanation.
                if (client is not null)
                {
                    try
                    {
                        if (port != 0)
                            RunClient(client, $"detach -p {port}", TimeSpan.FromSeconds(8));
                        else
                            TryDetachOurDevice(client);
                    }
                    catch (Exception ex)
                    {
                        AppLog.Write("usbip detach failed (continuing with the listener teardown): " + LogSafeException.Describe(ex));
                    }
                }
            }
            finally
            {
                try
                {
                    if (server is not null)
                    {
                        try
                        {
                            await server.StopAsync().ConfigureAwait(false);
                        }
                        catch
                        {
                        }

                        try
                        {
                            await server.DisposeAsync().ConfigureAwait(false);
                        }
                        catch
                        {
                        }
                    }
                }
                finally
                {
                    ShutdownGate.Release();
                }
            }
        });
    }

    /// <summary>Waits for a queued shutdown, so a fresh attach never races a detach of the same device.</summary>
    public static bool WaitForShutdown(TimeSpan timeout)
    {
        try
        {
            return _lastShutdown.Wait(timeout);
        }
        catch
        {
            return false;
        }
    }


    /// <summary>
    /// Removes a device this program attached in an earlier run and never detached - a kill, a power cut, a crash.
    /// Without it the machine keeps a tablet that appears in the game's list and never moves, and the only way out is
    /// a reboot.
    /// </summary>
    public static void CleanUpLeftoverDevice()
    {
        try
        {
            var client = ClientPath;
            if (client is null)
                return;

            // "The file is there" is not "the driver works". A service that is present but stopped leaves a device
            // the game sees and nothing ever moves; until now the interface kept saying the driver was installed, so
            // the one button that could repair it was hidden.
            var (exitCode, output) = RunClient(client, "port", TimeSpan.FromSeconds(8));
            if (exitCode != 0)
            {
                DriverUnresponsive = true;
                AppLog.Write($"driver: the client is present but did not answer (exit {exitCode}); "
                    + "the interface will offer to install it again");
                return;
            }

            DriverUnresponsive = false;

        }
        catch (Exception exception)
        {
            DriverUnresponsive = true;
            AppLog.Write("leftover device cleanup failed: " + LogSafeException.Describe(exception));
        }
    }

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
