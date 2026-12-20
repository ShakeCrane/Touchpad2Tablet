using AsusTouchpad;
using System.Diagnostics;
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
        if (e.Args is ["--verify-driver-packages"] or ["--check-game-drivers"] or ["--install-game-drivers", _])
        {
            // No UI, profile, tray, capture or single-instance activation during setup.
            Shutdown(Task.Run(() => GameDriverSetup.RunAsync(e.Args)).GetAwaiter().GetResult());
            return;
        }

        LanguagePreference.Initialize();
        if (L10n.Language is "ja" or "ko")
        {
            var fallback = L10n.Language == "ja" ? "Yu Gothic UI, Meiryo" : "Malgun Gothic";
            Resources["InterfaceFont"] = new System.Windows.Media.FontFamily(
                "pack://application:,,,/Assets/#T2T Text, " + fallback + ", Segoe UI");
        }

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
            // Another copy is already running, and the lock carries no version - so launching a freshly installed build
            // while an old copy sits in the tray used to look like "the upgrade did nothing": this process simply
            // exited and the old window came to the front. Say which copy is in the way.
            ReportOtherInstanceAndExit();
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


    /// <summary>
    /// Explains the hand-over, and says so out loud when the running copy is a different build. The single-instance lock
    /// is deliberately not version-specific, so this is the only place the two versions can meet.
    /// </summary>
    private void ReportOtherInstanceAndExit()
    {
        try { _activationEvent?.Set(); }
        catch (ObjectDisposedException) { }

        var mine = typeof(App).Assembly.GetName().Version?.ToString() ?? "?";
        var other = FindRunningInstance();

        AppLog.Write($"single instance: another copy is already running "
            + $"(this build {mine}, running {(other is null ? "unknown" : other.Value.Version)}"
            + $"{(other is null ? string.Empty : " at " + System.IO.Path.GetFileName(other.Value.Path))})");

        if (other is { } running && running.Version != mine)
        {
            // Different builds: the "upgrade did nothing" confusion is entirely about not knowing this.
            try
            {
                System.Windows.MessageBox.Show(
                    L10n.F($"已经有一个旧版本在运行：{running.Version}\n这一次启动的是：{mine}\n\n")
                    + L10n.T("请先在托盘图标上右键「退出」，再重新打开这个新版本。"),
                    "Touchpad2Tablet", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch
            {
                // A message box that cannot be shown must not keep this process alive.
            }
        }

        _activationEvent?.Dispose();
        _activationEvent = null;
        _instanceMutex?.Dispose();
        _instanceMutex = null;
        Shutdown();
    }

    /// <summary>Version and file name of the copy that owns the lock, if it can be found.</summary>
    private static (string Version, string Path)? FindRunningInstance()
    {
        try
        {
            var current = Environment.ProcessId;
            foreach (var process in Process.GetProcessesByName("Touchpad2Tablet"))
            {
                using (process)
                {
                    if (process.Id == current)
                        continue;

                    try
                    {
                        var path = process.MainModule?.FileName;
                        if (path is null)
                            continue;

                        var version = FileVersionInfo.GetVersionInfo(path).FileVersion;
                        if (!string.IsNullOrWhiteSpace(version))
                            return (version!, path);
                    }
                    catch
                    {
                        // Access to another process's module can be refused; the next one may answer.
                    }
                }
            }
        }
        catch
        {
            // Process enumeration is best effort.
        }

        return null;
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
        if (LanguagePreference.Restart)
        {
            try
            {
                var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
                if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                    start.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
                if (SettingsStore.ForceSafeMode) start.ArgumentList.Add("--safe");
                Process.Start(start);
            }
            catch (Exception ex)
            {
                AppLog.Write("Restart failed: " + Verbose(ex));
                System.Windows.MessageBox.Show(L10n.T("请手动重新打开应用。"), "Touchpad 2 Tablet");
            }
        }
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
                version = typeof(App).Assembly.GetName().Version?.ToString(),
                windowsBuild = Environment.OSVersion.Version.Build,
                detectedCount = devices.Count,
                hidCount = TouchpadDiscovery.HidDevices,
                rejectedCount = TouchpadDiscovery.HidDevices - TouchpadDiscovery.Accepted,
                omitted = TouchpadDiscovery.RejectedNotListed,
                rejectionReasons = TouchpadDiscovery.Rejected.GroupBy(r => r.Reason)
                    .Select(group => new { reason = group.Key, count = group.Count() }).ToArray(),
                devices = devices.Select(device => new
                {
                    name = device.Name,
                    vendorId = $"0x{device.Vendor:X4}",
                    productId = $"0x{device.Product:X4}",
                    inputReportLength = device.InputLength,
                    connection = device.Connection.ToString(),
                    descriptorCheck = DescriptorCheck.Run(device),
                    widthMm = device.Width,
                    heightMm = device.Height,
                    axes = device.Axes
                }).ToArray()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { status = "error", error = ex.GetType().Name, code = ex.HResult },
                new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (var device in devices)
                device.Dispose();
        }
    }
}
