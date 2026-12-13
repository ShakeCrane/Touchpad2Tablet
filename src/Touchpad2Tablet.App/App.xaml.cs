using AsusTouchpad;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Windows;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

public partial class App : System.Windows.Application
{
    private const string InstanceMutexName = @"Local\Touchpad2Tablet.Instance";
    private const string ActivationEventName = @"Local\Touchpad2Tablet.Activate";
    private Mutex? _instanceMutex;
    private EventWaitHandle? _activationEvent;
    private Thread? _activationThread;
    private bool _ownsMutex;

    /// <summary>Rate limit for repeated UI exceptions: same signature is logged once a minute.</summary>
    private static string? _lastUiExceptionSignature;
    private static DateTime _lastUiExceptionAt;


    /// <summary>
    /// Exception text that is safe to publish: no paths, and the message only when tracing was asked for. This log is
    /// pasted into public issues, and most failures here are file failures whose text starts with C:\Users\.
    /// </summary>
    private static string Verbose(Exception exception) =>
        SettingsStore.TraceReports
            ? LogSafeException.DescribeVerbose(exception)
            : LogSafeException.Describe(exception);

    private static string Verbose(object? fault) =>
        fault is Exception exception ? Verbose(exception) : Convert.ToString(fault?.GetType().Name ?? "null");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // A tray application must not die because one callback ran on the wrong thread: log what
        // happened and keep the process (and the pen state it is responsible for) alive.
        DispatcherUnhandledException += (_, args) =>
        {
            // A UI exception that repeats on every callback would otherwise rotate the 2 MB log every couple of
            // minutes and bury everything else. Same signature is logged once a minute; the count is kept.
            var signature = args.Exception.GetType().Name + ": " + args.Exception.Message;
            if (signature != _lastUiExceptionSignature || DateTime.UtcNow - _lastUiExceptionAt > TimeSpan.FromMinutes(1))
            {
                _lastUiExceptionSignature = signature;
                _lastUiExceptionAt = DateTime.UtcNow;
                try
        {
            AppLog.Write("unhandled UI exception: " + Verbose(args.Exception));

            // The lines written just before a crash are the ones worth having, and the buffer only reaches the disk
            // every 500 ms - which a crash does not wait for.
            AppLog.Flush();
        }
        catch
        {
        }
            }

            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            try
        {
            AppLog.Write("unhandled exception: " + Verbose(args.ExceptionObject));
            AppLog.Flush();
        }
        catch
        {
        }
        };

        if (e.Args.Any(arg => arg.Equals("--probe", StringComparison.OrdinalIgnoreCase)))
        {
            RunDeviceProbe();
            Shutdown();
            return;
        }

        if (e.Args.Any(arg => arg.Equals("--trace-reports", StringComparison.OrdinalIgnoreCase)))
        {
            SettingsStore.TraceReports = true;
            AppLog.Write("launched with --trace-reports: every pen report sent to the virtual tablet is logged");
        }

        if (e.Args.Any(arg => arg.Equals("--safe", StringComparison.OrdinalIgnoreCase)))
        {
            SettingsStore.ForceSafeMode = true;
            AppLog.Write("launched with --safe: stored mapping/click settings are ignored for this session");
        }

        _activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
        _instanceMutex = new Mutex(true, InstanceMutexName, out _ownsMutex);
        if (!_ownsMutex)
        {
            try { _activationEvent.Set(); }
            catch (ObjectDisposedException) { }
            _activationEvent.Dispose();
            _activationEvent = null;
            _instanceMutex.Dispose();
            _instanceMutex = null;
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();

        _activationThread = new Thread(WaitForActivationRequests)
        {
            IsBackground = true,
            Name = "Touchpad2Tablet single-instance activation"
        };
        _activationThread.Start();
    }

    private void WaitForActivationRequests()
    {
        while (true)
        {
            try
            {
                if (_activationEvent is null || !_activationEvent.WaitOne())
                    return;

                Dispatcher.Invoke(() =>
                {
                    if (MainWindow is not Window window)
                        return;

                    if (!window.IsVisible)
                        window.Show();
                    if (window.WindowState == WindowState.Minimized)
                        window.WindowState = WindowState.Normal;
                    window.Activate();
                });
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (InvalidOperationException)
            {
                return;
            }
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // The log is written by a background thread now, so the last lines have to be pushed out explicitly.
        AppLog.Flush();

        _activationEvent?.Dispose();
        _activationEvent = null;
        _activationThread?.Join(500);

        if (_ownsMutex)
        {
            try { _instanceMutex?.ReleaseMutex(); }
            // Thrown when this thread no longer owns the mutex, which is exactly the case we are unwinding.
            catch (ApplicationException) { }
        }

        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }

    private static void RunDeviceProbe()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Touchpad2Tablet", "Reports");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "device-probe.json");
        List<TouchpadDevice> devices = new();

        try
        {
            devices = TouchpadNative.Enumerate();
            var report = new
            {
                status = "ok",
                detectedCount = devices.Count,
                devices = devices.Select(device => new
                {
                    name = device.Name,
                    vendorId = $"0x{device.Vendor:X4}",
                    productId = $"0x{device.Product:X4}",
                    inputReportLength = device.InputLength,
                    widthMm = device.Width,
                    heightMm = device.Height,
                    axes = device.Axes
                }).ToArray()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { status = "error", error = ex.ToString() },
                new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (var device in devices)
                device.Dispose();
        }
    }
}
