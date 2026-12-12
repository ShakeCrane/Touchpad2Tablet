using AsusTouchpad;
using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Mapping;
using Touchpad2Tablet.Core.Output;
using Touchpad2Tablet.Core.Settings;
using Touchpad2Tablet.VirtualTablet;
using WpfListBox = System.Windows.Controls.ListBox;
using MediaBrush = System.Windows.Media.Brush;
using MediaBrushes = System.Windows.Media.Brushes;
using Ellipse = System.Windows.Shapes.Ellipse;
using RadioButton = System.Windows.Controls.RadioButton;
using Forms = System.Windows.Forms;

namespace Touchpad2Tablet.App;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings = SettingsStore.Load();

    /// <summary>
    /// True when this launch had no settings file yet: the first launch of a fresh install. Used once to say
    /// what is already prepared, instead of leaving a new user to guess whether anything is set up.
    /// </summary>
    /// <summary>True once the one-time note has been shown or dismissed in this launch.</summary>
    private bool _firstRunNoteDone;
    private readonly PenClickController _penClicks = new();
    private List<TouchpadDevice> _devices = new();
    private TouchpadReceiver? _receiver;
    private VMultiOutputDevice? _vmultiOutput;
    private VirtualTabletBackend? _tablet;
    private NativeMouseGate? _mouseGate;
    private bool _vmultiReconnectRequired;
    // Session counters: a single finger touch must leave hard evidence in the log.
    private long _frameCount;
    private long _singleFrames;
    private long _multiFrames;

    /// <summary>Frames in the current session that decoded to no contact at all.</summary>
    private long _emptyFrames;
    private long _penWrites;
    private long _lastTracedReportTick;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private const int FrameLatencyMask = 255;
    private readonly int[] _frameLatencyMicroseconds = new int[256];
    private int _frameLatencyIndex;
    private long _lastStatsFrames;
    private long _lastStatsPenWrites;
    private bool _lastTouchpadEnabled = true;
    private Forms.NotifyIcon? _tray;
    private readonly Dictionary<string, Forms.ToolStripMenuItem> _trayModeItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _activationTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private ForegroundApplicationMonitor? _foregroundMonitor;
    private ForegroundApplication? _foregroundApplication;
    private ForegroundApplication? _lastExternalForegroundApplication;
    private bool _foregroundIsSelf;
    private bool _serviceActive;
    /// <summary>Set while the session is locked or the machine is suspending.</summary>
    private bool _sessionSuspended;
    /// <summary>Environment.TickCount64 of the last frame that produced a pen write.</summary>
    private long _lastPenWriteTick;
    private bool _penHeldStale;
    /// <summary>Set when the touchpad reported its own removal; cleared by a device refresh.</summary>
    private bool _deviceRemoved;
    private string? _lastInputError;

    private PublishedSample? _lastPublished;

    /// <summary>
    /// The selected device path as a plain string. The frame path runs on the raw-input thread, where reading a
    /// WPF element (the combo box behind <c>SelectedDevice</c>) can throw - and that exception would be reported
    /// as a backend failure.
    /// </summary>
    private volatile string? _selectedDevicePath;

    /// <summary>True when the last stop confirmed its reader thread had finished; false means "do not free".</summary>
    private bool _lastStopWasClean = true;

    /// <summary>Throttles the "did the missing touchpad come back" probe.</summary>
    private DateTime _deviceRecoveryAfterUtc;

    /// <summary>Timing of the last activation/deactivation, in milliseconds; negative means "not measured".</summary>
    private double _activationLatencyMs = -1;
    private double _deactivationLatencyMs = -1;
    private DateTimeOffset? _activationRequestedAtUtc;
    private DateTimeOffset? _deactivationRequestedAtUtc;

    /// <summary>
    /// The "I touched it and nothing happened" window. It exists because the passive rules cannot tell "the user
    /// is not touching the pad" from "the pad reports nothing", and those need opposite fixes.
    /// </summary>
    private DateTimeOffset? _diagnoseUntil;
    private long _diagnoseFrameBase;
    private long _diagnoseEmptyBase;
    private bool _diagnoseStartedSession;
    private long _diagEmptyFrames;
    private long _diagSingleFrames;
    private long _diagMultiFrames;

    /// <summary>Last observation-window conclusion, ready to paste into an issue.</summary>
    private string? _diagnoseSummary;

    /// <summary>
    /// Conclusion of the last observation window. Kept for the session so the first page and the report can both
    /// say "the user asked about this and here is what we measured" instead of quietly forgetting it.
    /// </summary>
    private DiagnosticFinding? _lastDiagnoseFinding;
    private DateTimeOffset? _lastDiagnoseAtUtc;
    private (long Frames, long WithContact, long Empty, long Single, long Multi, int? ReportLength) _lastDiagnoseStats;

    /// <summary>
    /// Set when the configured backend cannot be used right now (e.g. the tablet driver is busy). It is a session
    /// override only: the profile keeps the user's choice, and clearing it restores the configured backend.
    /// </summary>
    // Written by the backend worker thread and read by the UI thread; without volatile the header could keep
    // reading a stale null and claim the configured backend while the pen is in use.
    private volatile string? _effectiveBackendOverride;

    /// <summary>The backend actually in use: the configured one unless a temporary override is in effect.</summary>
    private string EffectiveBackend => _effectiveBackendOverride ?? _settings.OutputBackend;

    /// <summary>False until the first device enumeration finished; the first-run note waits for it.</summary>
    private bool _devicesEnumerated;
    private string? _liveHintAction;

    /// <summary>Log-friendly gate counter: "n/a" when the filter is not running, instead of an empty value.</summary>
    private static string GateCount(long? count) => count?.ToString() ?? "n/a";

    /// <summary>Identifies the capture session a published sample came from, so a stale one can be spotted.</summary>
    private int _publishedSessionId;
    private DateTimeOffset? _captureStartedAtUtc;
    private double? _captureStartedCpuMs;
    private bool _settingsDirty;
    private volatile bool _captureStopping;

    /// <summary>
    /// Mirrors IsVisible for the frame thread, which may not touch WPF state.
    /// </summary>
    private volatile bool _previewVisible = true;

    /// <summary>True while a preview render is already queued, so frames cannot pile up on the UI thread.</summary>
    private volatile bool _previewPostPending;
    private long _lastPreviewRender;
    private volatile bool _previewTrailingScheduled;
    private DispatcherTimer? _previewTrailingTimer;

    /// <summary>
    /// Newest frame handed to the preview. Points and contact count travel together so a render can never
    /// show a finger from one frame with the count from another.
    /// </summary>
    private sealed record PreviewFrame(IReadOnlyList<TouchPoint> Points, uint Contacts);

    private volatile PreviewFrame? _pendingPreview;
    private bool _updateCheckRunning;
    /// <summary>
    /// True while the user is running the touch test from the device page. It listens to the touchpad and
    /// drives the preview, but never opens an output backend and never installs the mouse filter, so it is
    /// independent of the activation mode.
    /// </summary>
    private bool _testListening;
    private string? _checklistSignature;
    /// <summary>Snapshot of everything <see cref="UpdateActivationStatus"/> renders.</summary>
    private (bool Active, bool MappingEnabled, int Output, string Mode, uint ForegroundPid, bool DeviceRemoved, string BackendOverride) _renderedStatus;
    private (long AtTicks, string? Summary)? _externalTabletCache;
    /// <summary>Last position published to the virtual tablet, in device units.</summary>
    private ushort _tabletX;
    private ushort _tabletY;
    /// <summary>True once a position was published, so a lift can hover in place.</summary>
    private bool _tabletHasPosition;


    /// <summary>True while the virtual tablet backend is being started on the thread pool.</summary>
    private bool _tabletStartInFlight;
    /// <summary>
    /// Bumped whenever a capture session ends or a new tablet start begins, so an older asynchronous
    /// start cannot install a backend into a newer session.
    /// </summary>
    private int _sessionGeneration;
    /// <summary>Why the last asynchronous tablet start failed, for the status card.</summary>
    private string? _lastTabletStartFailure;
    /// <summary>When the tablet backend should be tried again (zero when no retry is pending).</summary>
    private DateTime _tabletRetryAtUtc;
    /// <summary>How many consecutive tablet retries were attempted for this activation.</summary>
    private int _tabletRetryAttempts;
    /// <summary>Consecutive external-detach re-attach attempts, reset once the client is back.</summary>
    private int _tabletReattachAttempts;
    private const int MaxTabletReattachAttempts = 3;
    private bool _receiverStartFailed;
    /// <summary>When the next capture-start attempt is allowed after a failure (5s cooldown).</summary>
    private DateTime _receiverRetryAfterUtc = DateTime.MinValue;
    /// <summary>Last failure text, so a retry loop logs once per distinct cause instead of spamming.</summary>
    private string? _lastReceiverError;
    private bool _loading = true;
    private bool _updatingRange;
    private bool _allowExit;
    private DispatcherTimer? _saveDebounce;
    private string? _reportPath;
    private string? _reportJson;
    private readonly Dictionary<uint, Ellipse> _touchDots = new();
    private static readonly MediaBrush[] TouchBrushes =
    {
        MediaBrushes.DeepSkyBlue, MediaBrushes.MediumSpringGreen, MediaBrushes.Gold,
        MediaBrushes.Violet, MediaBrushes.Coral, MediaBrushes.Cyan
    };
    private static readonly MediaBrush OkDotBrush = Frozen(0x9B, 0xD1, 0x3A);
    private static readonly MediaBrush AccentDotBrush = Frozen(0xFF, 0x66, 0xAA);
    private static readonly MediaBrush PauseDotBrush = Frozen(0xFF, 0xCC, 0x22);
    private static readonly MediaBrush OkTextBrush = Frozen(0xA6, 0xD9, 0x40);
    private static readonly MediaBrush PauseTextBrush = Frozen(0xFF, 0xCC, 0x22);
    // The preview canvas is a fixed 340x212; the touchpad surface is letterboxed inside it.
    private double _previewSurfaceX = 10;
    private double _previewSurfaceY = 8;
    private double _previewSurfaceWidth = 320;
    private double _previewSurfaceHeight = 196;

    private static MediaBrush Frozen(byte r, byte g, byte b)
    {
        var brush = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private TouchpadDevice? SelectedDevice =>
        DeviceCombo.SelectedIndex >= 0 && DeviceCombo.SelectedIndex < _devices.Count
            ? _devices[DeviceCombo.SelectedIndex]
            : null;

    public MainWindow()
    {
        InitializeComponent();
        InitializeTray();
        LoadSettings();
        RefreshDevices();
        _activationTimer.Tick += ActivationTimer_Tick;
        _statsTimer.Tick += StatsTimer_Tick;
        Loaded += MainWindow_Loaded;
        IsVisibleChanged += Window_IsVisibleChanged;
        StateChanged += Window_StateChanged;
        Closing += MainWindow_Closing;

        // Locking the screen, switching user or suspending must not leave a pen mounted over a screen
        // nobody is looking at (the spec calls this out explicitly).
        SystemEvents.SessionSwitch += MainWindow_SessionSwitch;
        SystemEvents.DisplaySettingsChanged += MainWindow_DisplaySettingsChanged;
        SystemEvents.PowerModeChanged += MainWindow_PowerModeChanged;
    }

    private void InitializeTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("打开 Touchpad2Tablet", null, (_, _) => Dispatcher.BeginInvoke(new Action(ShowFromTray)));

        var modeMenu = new Forms.ToolStripMenuItem("运行模式");
        AddTrayMode(modeMenu, ActivationPolicy.AlwaysOn, "总是开启");
        AddTrayMode(modeMenu, ActivationPolicy.Whitelist, "程序白名单");
        AddTrayMode(modeMenu, ActivationPolicy.Blacklist, "程序黑名单");
        AddTrayMode(modeMenu, ActivationPolicy.AlwaysOff, "总是关闭");
        menu.Items.Add(modeMenu);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("检查更新…", null,
            (_, _) => Dispatcher.BeginInvoke(new Action(() => _ = CheckForUpdatesAsync(trayInitiated: true))));
        menu.Items.Add("退出", null, (_, _) => Dispatcher.BeginInvoke(new Action(ExitApplication)));

        _tray = new Forms.NotifyIcon
        {
            Text = "Touchpad2Tablet",
            Icon = LoadTrayIcon(),
            Visible = true,
            ContextMenuStrip = menu
        };
        _tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(ShowFromTray));
    }

    /// <summary>
    /// Uses the icon embedded in the executable by ApplicationIcon, so the tray, the window and the
    /// file in Explorer always show the same artwork even in a single-file publish.
    /// </summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exe))
            {
                var extracted = System.Drawing.Icon.ExtractAssociatedIcon(exe);
                if (extracted is not null)
                    return extracted;
            }
        }
        catch
        {
            // Fall through to the stock icon rather than failing to start the tray.
        }

        return System.Drawing.SystemIcons.Application;
    }

    private void AddTrayMode(Forms.ToolStripMenuItem parent, string mode, string label)
    {
        var item = new Forms.ToolStripMenuItem(label);
        item.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() => SetActivationMode(mode)));
        _trayModeItems[mode] = item;
        parent.DropDownItems.Add(item);
    }

    private void UpdateTrayModeChecks()
    {
        foreach (var (mode, item) in _trayModeItems)
            item.Checked = string.Equals(_settings.ActivationMode, mode, StringComparison.OrdinalIgnoreCase);
    }

    private void LoadSettings()
    {
        _loading = true;
        StartupCheckBox.IsChecked = StartupManager.IsEnabled();
        _settings.StartWithWindows = StartupCheckBox.IsChecked == true;
        _settings.CloseToTray = true;
        _settings.WhitelistApplications ??= new List<string>();
        _settings.BlacklistApplications ??= new List<string>();
        if (!new[] { ActivationPolicy.AlwaysOn, ActivationPolicy.Whitelist, ActivationPolicy.Blacklist, ActivationPolicy.AlwaysOff }
            .Contains(_settings.ActivationMode, StringComparer.OrdinalIgnoreCase))
            // Unknown/corrupt mode must fall back to the safe whitelist, never to always-on.
            _settings.ActivationMode = ActivationPolicy.Whitelist;
        SyncActivationModeOptions();
        UpdateApplicationLists();
        UpdateTrayModeChecks();
        StartMinimizedCheckBox.IsChecked = _settings.StartMinimized;
        InvertXCheckBox.IsChecked = _settings.InvertX;
        InvertYCheckBox.IsChecked = _settings.InvertY;
        TipDownCheckBox.IsChecked = _settings.TipDownOnContact;
        SuppressNativeCheckBox.IsChecked = _settings.SuppressNativeMouseMove;
        _penClicks.Mode = _settings.TipDownOnContact ? PenClickMode.ContactClicks : PenClickMode.MoveOnly;

        AreaLeftSlider.Value = Math.Clamp(_settings.AreaLeft, 0, 95);
        AreaTopSlider.Value = Math.Clamp(_settings.AreaTop, 0, 95);
        AreaWidthSlider.Maximum = Math.Max(5, 100 - AreaLeftSlider.Value);
        AreaHeightSlider.Maximum = Math.Max(5, 100 - AreaTopSlider.Value);
        AreaWidthSlider.Value = Math.Clamp(_settings.AreaWidth, 5, AreaWidthSlider.Maximum);
        AreaHeightSlider.Value = Math.Clamp(_settings.AreaHeight, 5, AreaHeightSlider.Maximum);
        UpdateRangeLabels();
        BackendCombo.SelectedValue = string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
            ? "tablet"
            : "vmulti";
        RefreshMonitorChoices();
        RotationSlider.Value = Math.Clamp(_settings.RotationDegrees, RotationSlider.Minimum, RotationSlider.Maximum);
        RotationValue.Text = $"{RotationSlider.Value:F0}°";
        UpdateAreaPreview();
        UpdateBackendDetail();
        _loading = false;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        EnableDarkTitleBar();
        AppLog.Write($"started version={Assembly.GetExecutingAssembly().GetName().Version} "
            + $"pid={Environment.ProcessId} session={Process.GetCurrentProcess().SessionId}");
        var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
        AppLog.Write($"display: virtual screen {screenWidth}x{screenHeight} at ({screenX},{screenY}), "
            + $"dpi={PointerInterop.SystemDpi()} (a virtualised process reports the scaled size here)");
        var minimized = Environment.GetCommandLineArgs().Any(arg =>
            arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        if (_settings.WasCreated)
        {
            // First launch: the window shows because this is a manual start, not because the setting was
            // changed. Leaving StartMinimized at its default means later autostart launches sit quietly in
            // the tray instead of opening a window at every login.
            AppLog.Write("first run: showing the window and selecting the touchpad");
        }

        UpdateDriverPrompt();

        if (minimized && _settings.StartMinimized)
        {
            Hide();
            FooterStatus.Text = "Touchpad2Tablet 已在系统托盘运行。";
        }

        // The constructor already enumerated, but it ran before the window existed and before the
        // first-run defaults were applied. Only repeat it when that first attempt could not settle on
        // a device, so a normal start does not enumerate (and stop capture) twice.
        if (SelectedDevice is null)
            RefreshDevices();

        RefreshVMultiStatus();
        try
        {
            _foregroundMonitor = new ForegroundApplicationMonitor(ForegroundApplicationMonitor_Changed);
        }
        catch (Exception ex)
        {
            // Event hooks are normally available. Keep a low-frequency fallback on restricted systems.
            FooterStatus.Text = "Windows 前台事件监听不可用，已启用低频备用检测：" + ex.Message;
            // Watchdog is started below even when the event hook succeeds.
        }

        _previewVisible = PreviewWanted;

        UpdateFirstRunNote();
        _activationTimer.Start();
        ActivationTimer_Tick(this, EventArgs.Empty);
    }

    /// <summary>Makes the non-client area follow the dark window chrome instead of staying light.</summary>
    private void EnableDarkTitleBar()
    {
        try
        {
            var handle = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
                return;

            var enabled = 1;
            // 20 = DwmSetWindowAttribute.DWMWA_USE_IMMERSIVE_DARK_MODE (Windows 10 2004+).
            _ = DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
        }
        catch
        {
            // A light title bar is cosmetic; never let it stop the window from opening.
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void ForegroundApplicationMonitor_Changed(ForegroundApplication? foreground, bool isOwnProcess)
    {
        Dispatcher.BeginInvoke(new Action(() => ActivationTimer_Tick(this, EventArgs.Empty)));
    }

    private void ActivationTimer_Tick(object? sender, EventArgs e)
    {
        var foreground = ForegroundApplicationDetector.GetCurrent(out var isOwnProcess);
        _foregroundIsSelf = isOwnProcess;
        _foregroundApplication = isOwnProcess ? null : foreground;
        if (foreground is not null)
            _lastExternalForegroundApplication = foreground;

        RecoverRemovedDeviceIfAny();
        EvaluateActivationState();
    }

    /// <summary>
    /// After a touchpad is unplugged or disabled the watchdog deliberately refuses to reopen the dead handle.
    /// Without this the only way back was a manual refresh - so re-enumerate every couple of seconds and, when
    /// the same device is present again, rebuild the session by itself.
    /// </summary>
    private void RecoverRemovedDeviceIfAny()
    {
        if (!_deviceRemoved || DateTime.UtcNow < _deviceRecoveryAfterUtc)
            return;

        _deviceRecoveryAfterUtc = DateTime.UtcNow.AddSeconds(2);

        try
        {
            using var probe = TouchpadNative.Enumerate()
                .FirstOrDefault(device => string.Equals(device.Path, _settings.SelectedDevicePath,
                    StringComparison.OrdinalIgnoreCase));

            if (probe is null)
                return;

            AppLog.Write("touchpad reappeared: refreshing devices and restarting capture");
            RefreshDevices();
        }
        catch (Exception ex)
        {
            AppLog.Write("touchpad recovery probe failed: " + ex.Message);
        }
    }

    private void EvaluateActivationState()
    {
        var shouldBeActive = !_sessionSuspended && ActivationPolicy.ShouldActivate(
            _settings.ActivationMode,
            _foregroundApplication?.ProcessName,
            _foregroundApplication?.ExecutablePath,
            _foregroundIsSelf,
            _settings.WhitelistApplications,
            _settings.BlacklistApplications);

        if (shouldBeActive != _serviceActive)
        {
            if (shouldBeActive)
                _activationRequestedAtUtc = DateTimeOffset.UtcNow;
            else
                _deactivationRequestedAtUtc = DateTimeOffset.UtcNow;

            _serviceActive = shouldBeActive;
            _receiverStartFailed = false;
            _receiverRetryAfterUtc = DateTime.MinValue;
            _lastReceiverError = null;
            _tabletRetryAtUtc = DateTime.MinValue;
            _tabletRetryAttempts = 0;
            if (_serviceActive)
            {
                if (_testListening)
                {
                    AppLog.Write("touch test: stopping, a real activation needs the output backend");
                    _testListening = false;
                    UpdateTouchTestButton();
                    StopCapture();
                }

                StartBackgroundCapture();
            }
            else
                StopCapture();
        }
        else if ((_serviceActive || _testListening) && _receiver is null && DateTime.UtcNow >= _receiverRetryAfterUtc)
        {
            StartBackgroundCapture();
        }

        UpdateActivationStatus();
    }

    private void UpdateActivationStatus()
    {
        // The watchdog calls this four times a second. Re-rendering identical text on every tick was
        // allocating a few strings and WPF property updates each time (about 2.7k objects per 12 minutes in
        // a heap that never needed to collect), so skip the work when nothing it shows has changed.
        var outputKind = _tablet is { IsRunning: true } ? 2 : _vmultiOutput is not null ? 1 : 0;
        var current = (
            _serviceActive,
            TouchpadControl.Enabled,
            outputKind,
            _settings.ActivationMode ?? string.Empty,
            _foregroundApplication?.ProcessId ?? 0,
            _deviceRemoved,
            // A temporary fallback changes what the header should say, so it has to be part of the change check;
            // without it the header kept claiming the configured backend after a fallback.
            _effectiveBackendOverride ?? string.Empty);

        if (current == _renderedStatus && SelectedDevice is not null)
            return;

        _renderedStatus = current;
        // The filter is the only thing that stops the touchpad's own relative movement from
        // fighting the absolute pen, so it must be live exactly while this software is working.
        _mouseGate?.SetEnabled(_serviceActive && _receiver is not null);
        var mode = ActivationPolicy.Normalize(_settings.ActivationMode) switch
        {
            ActivationPolicy.AlwaysOn => "总是开启",
            ActivationPolicy.Whitelist => "程序白名单",
            ActivationPolicy.Blacklist => "程序黑名单",
            _ => "总是关闭"
        };

        CurrentForegroundText.Text = _foregroundIsSelf
            ? _lastExternalForegroundApplication is null
                ? "Touchpad2Tablet 设置窗口（当前不匹配任何应用规则）"
                : $"Touchpad2Tablet 设置窗口 · 上一个程序：{_lastExternalForegroundApplication.DisplayName}"
            : _foregroundApplication is null
                ? "未识别到前台程序"
                : $"{_foregroundApplication.DisplayName} · {_foregroundApplication.ExecutablePath ?? "路径不可读"}";

        var mappingPaused = _serviceActive && !TouchpadControl.Enabled;
        var hasOutput = _tablet is { IsRunning: true } || _vmultiOutput is not null;
        StatusBadge.Text = !_serviceActive
            ? "已暂停"
            : mappingPaused ? "紧急暂停"
            : hasOutput ? "工作中" : "仅预览";
        StatusDot.Fill = _serviceActive && !mappingPaused && hasOutput ? OkDotBrush : PauseDotBrush;
        HeaderReasonText.Text = DescribeActivationReason();

        ActivationModeSummary.Text = $"当前模式：{mode}";
        ActivationStateText.Text = !_serviceActive
            ? "当前状态：暂停工作"
            : TouchpadControl.Enabled ? "当前状态：允许工作" : "当前状态：紧急暂停";
        ActivationStateText.Foreground = _serviceActive ? OkTextBrush : PauseTextBrush;

        if (!_serviceActive)
            ServiceStatusText.Text = "后台驻留正常，触摸板输入监听已暂停。";
        else if (!TouchpadControl.Enabled)
            ServiceStatusText.Text = "已紧急暂停映射（Ctrl+Alt+F12 再按一次恢复）。";
        else if (SelectedDevice is null)
            ServiceStatusText.Text = "当前模式允许工作，但尚未选择可用的触摸板。";
        else if (_receiver is not null && (_tablet is { IsRunning: true } || _vmultiOutput is not null))
            ServiceStatusText.Text = (_tablet is { IsRunning: true } ? "虚拟数位板已挂载：" : "虚拟笔输出已连接：")
                + (_settings.TipDownOnContact
                    ? "单指触摸=笔尖按下，离开或多指=抬笔。"
                    : "单指移动=笔尖位置，不按笔尖（仅移动）；需要点击请用键盘或打开“单指接触时按下笔尖”。");
        else if (_receiver is not null)
            ServiceStatusText.Text = "后台监听已启动，但未连接兼容 VMulti；当前仅预览，不输出笔输入。";
        else if (_receiverStartFailed)
            ServiceStatusText.Text = "后台输入监听启动失败；请刷新设备或检查兼容性。";
        else
            ServiceStatusText.Text = "正在启动后台输入监听…";
    
        // Keep the device-test page in step with whatever the state machine just decided.
        UpdateChecklist();
        RefreshPreviewWanted();
        UpdateLiveHint();
        UpdateTouchCanvasSize();
}

    /// <summary>
    /// One short line for the header: which rule decided the current state. Reads the same state the
    /// service uses, so the header can never claim something the output path is not doing.
    /// </summary>
    private string DescribeActivationReason()
    {
        var mode = _settings.ActivationMode;
        if (string.Equals(mode, ActivationPolicy.AlwaysOff, StringComparison.OrdinalIgnoreCase))
            return "运行模式：总是关闭";

        if (string.Equals(mode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase))
            return _serviceActive ? "运行模式：总是开启" : "运行模式：总是开启 · 服务未就绪";

        var whitelist = string.Equals(mode, ActivationPolicy.Whitelist, StringComparison.OrdinalIgnoreCase);
        if (_foregroundIsSelf)
            return whitelist ? "设置窗口在前台 · 白名单模式暂停" : "设置窗口在前台 · 黑名单模式暂停";

        var name = _foregroundApplication?.DisplayName;
        if (string.IsNullOrEmpty(name))
            return whitelist ? "白名单模式 · 未识别前台程序" : "黑名单模式 · 未识别前台程序";

        return whitelist
            ? (_serviceActive ? $"白名单命中：{name}" : $"白名单未命中：{name}")
            : (_serviceActive ? $"黑名单未命中：{name}" : $"黑名单命中：{name}");
    }

    /// <summary>
    /// The four mode cards replace the old combo box. Listening to Checked (not Click) keeps the
    /// keyboard and assistive-technology paths equivalent; the guard makes the sync below a no-op,
    /// so setting the selection programmatically can never re-enter this handler.
    /// </summary>
    private void ActivationModeOption_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string mode })
            return;

        if (string.Equals(_settings.ActivationMode, mode, StringComparison.OrdinalIgnoreCase))
            return;

        SetActivationMode(mode);
        UpdateBackendDetail();
    }

    private void SyncActivationModeOptions()
    {
        var mode = _settings.ActivationMode;
        ModeAlwaysOn.IsChecked = string.Equals(mode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase);
        ModeWhitelist.IsChecked = string.Equals(mode, ActivationPolicy.Whitelist, StringComparison.OrdinalIgnoreCase);
        ModeBlacklist.IsChecked = string.Equals(mode, ActivationPolicy.Blacklist, StringComparison.OrdinalIgnoreCase);
        ModeAlwaysOff.IsChecked = string.Equals(mode, ActivationPolicy.AlwaysOff, StringComparison.OrdinalIgnoreCase);
    }

    private void SetActivationMode(string mode)
    {
        if (!new[] { ActivationPolicy.AlwaysOn, ActivationPolicy.Whitelist, ActivationPolicy.Blacklist, ActivationPolicy.AlwaysOff }
            .Contains(mode, StringComparer.OrdinalIgnoreCase))
            return;

        _settings.ActivationMode = mode;
        SyncActivationModeOptions();
        SaveSettings();
        UpdateTrayModeChecks();
        EvaluateActivationState();
    }

    private void UpdateApplicationLists()
    {
        WhitelistListBox.ItemsSource = null;
        WhitelistListBox.ItemsSource = _settings.WhitelistApplications;
        BlacklistListBox.ItemsSource = null;
        BlacklistListBox.ItemsSource = _settings.BlacklistApplications;
    }

    private void AddForegroundToWhitelist_Click(object sender, RoutedEventArgs e) =>
        AddForegroundApplication(_settings.WhitelistApplications);

    private void AddForegroundToBlacklist_Click(object sender, RoutedEventArgs e) =>
        AddForegroundApplication(_settings.BlacklistApplications);

    private void AddForegroundApplication(List<string> target)
    {
        if (_lastExternalForegroundApplication is null)
        {
            FooterStatus.Text = "尚未识别上一个前台程序。请先打开目标程序，再切回 Touchpad2Tablet。";
            return;
        }

        var executable = _lastExternalForegroundApplication.ExecutablePath;
        var entry = string.IsNullOrWhiteSpace(executable)
            ? _lastExternalForegroundApplication.ProcessName + ".exe"
            : ActivationPolicy.NormalizePath(executable);

        AddApplication(target, entry);
    }

    private void BrowseWhitelist_Click(object sender, RoutedEventArgs e) =>
        BrowseApplications(_settings.WhitelistApplications);

    private void BrowseBlacklist_Click(object sender, RoutedEventArgs e) =>
        BrowseApplications(_settings.BlacklistApplications);

    private void BrowseApplications(List<string> target)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择要加入规则的程序",
            Filter = "Windows 程序 (*.exe)|*.exe",
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        foreach (var path in dialog.FileNames)
            AddApplication(target, path);
    }

    private void AddApplication(List<string> target, string path)
    {
        var entry = ActivationPolicy.NormalizePath(path);
        if (target.Any(existing => string.Equals(existing, entry, StringComparison.OrdinalIgnoreCase)))
        {
            FooterStatus.Text = "该程序已经在列表中。";
            return;
        }

        target.Add(entry);
        SaveSettings();
        UpdateApplicationLists();
        EvaluateActivationState();
        FooterStatus.Text = $"已添加程序：{Path.GetFileName(entry)}";
    }

    private void RemoveWhitelist_Click(object sender, RoutedEventArgs e) =>
        RemoveApplication(_settings.WhitelistApplications, WhitelistListBox);

    private void RemoveBlacklist_Click(object sender, RoutedEventArgs e) =>
        RemoveApplication(_settings.BlacklistApplications, BlacklistListBox);

    private void RemoveApplication(List<string> target, WpfListBox list)
    {
        if (list.SelectedItem is not string selected)
            return;

        target.Remove(selected);
        SaveSettings();
        UpdateApplicationLists();
        EvaluateActivationState();
    }

    private void RefreshDevices_Click(object sender, RoutedEventArgs e) => RefreshDevices();

    private void RefreshDevices()
    {
        StopCapture();
        _receiverStartFailed = false;
        _deviceRemoved = false;
        // A manual refresh is the user's way of saying "try again now".
        if (_receiverRetryAfterUtc != DateTime.MinValue)
            _receiverRetryAfterUtc = DateTime.MinValue;
        var oldPath = _settings.SelectedDevicePath;
        var oldSignature = _settings.SelectedDeviceSignature;

        // The reader thread reads device descriptors. If the previous stop could not confirm its thread had
        // finished, freeing them here would leave that thread dereferencing freed memory; leaking a handful of
        // descriptors is the lesser evil, and it is recorded so the case is visible.
        if (_lastStopWasClean)
        {
            foreach (var device in _devices)
                device.Dispose();
        }
        else
        {
            AppLog.Write("refresh: previous reader did not stop cleanly; keeping the old device objects alive");
            _lastStopWasClean = true;
        }

        _devices.Clear();

        try
        {
            _devices = TouchpadNative.Enumerate();
            Volatile.Write(ref _lastPublished, null);
        }
        catch (Exception ex)
        {
            FooterStatus.Text = "设备枚举失败：" + ex.Message;
        }

        _devicesEnumerated = true;

        // A refresh may be exactly when the touchpad finally shows up.
        UpdateFirstRunNote();

        _loading = true;
        DeviceCombo.ItemsSource = _devices.Select(device =>
        {
            var size = device.Width.HasValue && device.Height.HasValue
                ? $"{device.Width.Value:F0} × {device.Height.Value:F0} mm"
                : "尺寸未知";
            return $"{device.Name} [{device.Vendor:X4}:{device.Product:X4}] · {size}";
        }).ToArray();

        var selectedIndex = _devices.FindIndex(device =>
            string.Equals(device.Path, oldPath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(device.Signature, oldSignature, StringComparison.OrdinalIgnoreCase));

        // First run (or a device that is no longer present): pick a sensible default instead of
        // leaving the list unselected - a fresh user would otherwise see "choose a touchpad" and get
        // no input at all. The largest physical surface is almost always the laptop. panel; the list
        // is still there to switch, and the choice is logged.
        if (selectedIndex < 0 && _devices.Count > 0)
            selectedIndex = PickDefaultDeviceIndex();

        DeviceCombo.SelectedIndex = selectedIndex;
        _loading = false;

        AppLog.Write($"devices: found={_devices.Count} selectedIndex={DeviceCombo.SelectedIndex} "
            + $"savedPath={(string.IsNullOrEmpty(_settings.SelectedDevicePath) ? "<none>" : _settings.SelectedDevicePath)}");

        if (SelectedDevice is { } selected)
        {
            _settings.SelectedDevicePath = selected.Path;
            _settings.SelectedDeviceSignature = selected.Signature;
            FooterStatus.Text = $"已识别触摸板：{selected.Name}。";
            AppLog.Write($"devices: using '{selected.Name}' {selected.Vendor:X4}:{selected.Product:X4}");
        }
        else if (_devices.Count == 0)
        {
            FooterStatus.Text = "未发现可读取的 Windows Precision Touchpad。可以生成诊断报告帮助定位问题。";
        }
        else
        {
            FooterStatus.Text = $"发现 {_devices.Count} 个触摸板，请选择要使用的设备。";
        }

        _selectedDevicePath = SelectedDevice?.Path;
        UpdateDeviceSummary();
        UpdateStatusBadge();
        UpdateTouchCanvasSize();
        SaveSettings();
        EvaluateActivationState();

        // One line with everything a triage needs before the first question is asked. The probes can print the
        // same thing, but a user only ever sends the log.
        AppLog.Write($"environment: session={Process.GetCurrentProcess().SessionId} "
            + $"dpi={PointerInterop.SystemDpi()} screen={PointerInterop.VirtualScreen()} "
            + $"touchpads={_devices.Count} backend={_settings.OutputBackend} "
            + $"driver={(VirtualTabletBackend.ClientPath is null ? "missing" : "present")} "
            + $"selected={(SelectedDevice is { } picked ? $"{picked.Vendor:X4}:{picked.Product:X4}" : "none")}");
    }

    /// <summary>
    /// Default device for a first run: the largest physical touchpad surface, falling back to the
    /// longest input report and then to the first entry. On this machine two collections claim to be
    /// a "HID-compliant touch pad" (a 117 x 75.5 mm one and the 124 x 80 mm built-in panel), and the
    /// bigger surface is the one the user means.
    /// </summary>
    /// <summary>
    /// Picks the touchpad to listen to when the profile has none yet.
    ///
    /// The integrated panel wins even when a USB device advertises a slightly larger surface: a wireless
    /// receiver exposes a "touch pad" collection too (a Logitech C548 does), and choosing it means the user's
    /// real touchpad does nothing while the app looks healthy. Only when no integrated device exists does the
    /// largest surface decide, which is the old behaviour.
    /// </summary>
    private int PickDefaultDeviceIndex()
    {
        var best = 0;
        var bestScore = (-1, -1d, -1);

        for (var i = 0; i < _devices.Count; i++)
        {
            var device = _devices[i];
            var integrated = !device.Path.Contains("VID_", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            var area = device.Width is { } w && device.Height is { } h ? w * h : -1d;
            var score = (integrated, area, device.InputLength);

            if (score.CompareTo(bestScore) > 0)
            {
                best = i;
                bestScore = score;
            }
        }

        return best;
    }

    private void DeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        DeviceCombo_SelectionChangedCore(sender, e);
        UpdateAreaPreview();
    }

    private void DeviceCombo_SelectionChangedCore(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;

        if (SelectedDevice is { } selected)
        {
            _settings.SelectedDevicePath = selected.Path;
            _settings.SelectedDeviceSignature = selected.Signature;
        }

        StopCapture();
        _receiverStartFailed = false;
        SaveSettings();
        UpdateDeviceSummary();
        UpdateStatusBadge();
        EvaluateActivationState();
    }

    private void UpdateDeviceSummary()
    {
        if (SelectedDevice is not { } device)
        {
            DeviceSummary.Text = _devices.Count == 0
                ? "未发现兼容的 Precision Touchpad。设备可能使用了非标准 HID 描述符，或 Windows 未将其暴露为 Raw Input 触摸板。"
                : $"发现 {_devices.Count} 个设备，但尚未选择。";
            return;
        }

        var width = device.Width.HasValue ? $"{device.Width.Value:F1} mm" : "未知";
        var height = device.Height.HasValue ? $"{device.Height.Value:F1} mm" : "未知";
        DeviceSummary.Text =
            $"{device.Name}\nVID/PID：{device.Vendor:X4}:{device.Product:X4}\n"
            + $"物理尺寸：{width} × {height}\n"
            + $"输入报告长度：{device.InputLength} bytes · 坐标轴：{device.Axes.Count}";
    }

    private void UpdateStatusBadge()
    {
        HeaderDeviceText.Text = SelectedDevice?.Name
            ?? (_devices.Count == 0 ? "未发现触摸板" : "未选择设备");
    }

    private void Range_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading || _updatingRange)
            return;

        _updatingRange = true;
        AreaWidthSlider.Maximum = Math.Max(5, 100 - AreaLeftSlider.Value);
        AreaHeightSlider.Maximum = Math.Max(5, 100 - AreaTopSlider.Value);
        if (AreaWidthSlider.Value > AreaWidthSlider.Maximum)
            AreaWidthSlider.Value = AreaWidthSlider.Maximum;
        if (AreaHeightSlider.Value > AreaHeightSlider.Maximum)
            AreaHeightSlider.Value = AreaHeightSlider.Maximum;
        _updatingRange = false;

        _settings.AreaLeft = AreaLeftSlider.Value;
        _settings.AreaTop = AreaTopSlider.Value;
        _settings.AreaWidth = AreaWidthSlider.Value;
        _settings.AreaHeight = AreaHeightSlider.Value;
        UpdateRangeLabels();
        SaveSettings();
    }

    private void UpdateRangeLabels()
    {
        AreaLeftValue.Text = $"{AreaLeftSlider.Value:F0}%";
        AreaTopValue.Text = $"{AreaTopSlider.Value:F0}%";
        AreaWidthValue.Text = $"{AreaWidthSlider.Value:F0}%";
        AreaHeightValue.Text = $"{AreaHeightSlider.Value:F0}%";
        UpdateAreaPreview();
    }

    /// <summary>
    /// Draws the active area on the preview canvas straight from the four percentage sliders, so the
    /// numbers and the picture can never disagree. The surface box inside the canvas follows the
    /// selected device's real width/height ratio; axis labels flip with the inversion checkboxes and
    /// the block itself rotates with the rotation slider.
    /// </summary>
    private void UpdateAreaPreview()
    {
        if (AreaPreviewRect is null || AreaPreviewLabel is null)
            return;

        UpdatePreviewSurface();

        var left = Math.Clamp(AreaLeftSlider.Value, 0, 100) / 100d;
        var top = Math.Clamp(AreaTopSlider.Value, 0, 100) / 100d;
        var width = Math.Clamp(AreaWidthSlider.Value, 1, 100) / 100d;
        var height = Math.Clamp(AreaHeightSlider.Value, 1, 100) / 100d;

        var x = _previewSurfaceX + left * _previewSurfaceWidth;
        var y = _previewSurfaceY + top * _previewSurfaceHeight;
        var w = Math.Max(4, Math.Min(width * _previewSurfaceWidth, _previewSurfaceWidth * (1 - left)));
        var h = Math.Max(4, Math.Min(height * _previewSurfaceHeight, _previewSurfaceHeight * (1 - top)));

        System.Windows.Controls.Canvas.SetLeft(AreaPreviewRect, x);
        System.Windows.Controls.Canvas.SetTop(AreaPreviewRect, y);
        AreaPreviewRect.Width = w;
        AreaPreviewRect.Height = h;

        var rotation = RotationSlider.Value;
        AreaPreviewRect.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        AreaPreviewRect.RenderTransform = Math.Abs(rotation) < 0.01
            ? System.Windows.Media.Transform.Identity
            : new System.Windows.Media.RotateTransform(rotation);

        var areaText = $"保留 {width * 100:F0}% × {height * 100:F0}%，起点 {left * 100:F0}% / {top * 100:F0}%";
        if (SelectedDevice is { Width: float deviceWidth, Height: float deviceHeight })
            areaText += $"（{deviceWidth * width:F1} × {deviceHeight * height:F1} mm）";
        AreaPreviewLabel.Text = areaText;

        if (AreaPreviewUsedLabel is not null)
        {
            System.Windows.Controls.Canvas.SetLeft(AreaPreviewUsedLabel, x + 10);
            System.Windows.Controls.Canvas.SetTop(AreaPreviewUsedLabel, y + 8);
            AreaPreviewUsedLabel.Visibility = w > 70 && h > 34 ? Visibility.Visible : Visibility.Collapsed;
        }

        // Axis hints follow the surface edges, so they stay pinned to the picture at any aspect ratio.
        System.Windows.Controls.Canvas.SetLeft(AreaPreviewXAxis, _previewSurfaceX + 8);
        System.Windows.Controls.Canvas.SetTop(AreaPreviewXAxis, _previewSurfaceY + _previewSurfaceHeight - 22);
        System.Windows.Controls.Canvas.SetLeft(AreaPreviewYAxis, _previewSurfaceX + _previewSurfaceWidth - 42);
        System.Windows.Controls.Canvas.SetTop(AreaPreviewYAxis, _previewSurfaceY + _previewSurfaceHeight - 22);

        var invertX = InvertXCheckBox.IsChecked == true;
        var invertY = InvertYCheckBox.IsChecked == true;
        AreaPreviewXAxis.Text = invertX ? "X ←" : "X →";
        AreaPreviewYAxis.Text = invertY ? "Y ↑" : "Y ↓";

        var parts = new List<string> { SelectedDevice?.Name ?? "触摸板" };
        if (invertX || invertY)
        {
            var axes = invertX && invertY ? "X 与 Y" : invertX ? "X" : "Y";
            parts.Add($"反转 {axes} 轴");
        }

        if (Math.Abs(rotation) >= 0.01)
            parts.Add($"旋转 {rotation:F0}°");

        AreaPreviewDetail.Text = string.Join(" · ", parts);
    }

    /// <summary>
    /// The preview canvas is a constant 340x212; the touchpad surface is letterboxed inside it using
    /// the device's real width/height ratio, so the picture has the same shape as the pad itself.
    /// </summary>
    private void UpdatePreviewSurface()
    {
        const double canvasWidth = 340;
        const double canvasHeight = 212;
        const double maxWidth = 320;
        const double maxHeight = 196;

        var aspect = SelectedDevice is { Width: float deviceWidth, Height: float deviceHeight }
                     && deviceWidth > 0 && deviceHeight > 0
            ? deviceWidth / (double)deviceHeight
            : 16d / 9d;

        var width = Math.Min(maxWidth, maxHeight * aspect);
        var height = width / aspect;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * aspect;
        }

        _previewSurfaceWidth = width;
        _previewSurfaceHeight = height;
        _previewSurfaceX = (canvasWidth - width) / 2;
        _previewSurfaceY = (canvasHeight - height) / 2;

        if (AreaPreviewSurface is not null)
        {
            System.Windows.Controls.Canvas.SetLeft(AreaPreviewSurface, _previewSurfaceX);
            System.Windows.Controls.Canvas.SetTop(AreaPreviewSurface, _previewSurfaceY);
            AreaPreviewSurface.Width = width;
            AreaPreviewSurface.Height = height;
        }

        if (AreaPreviewSurfaceSize is not null)
            AreaPreviewSurfaceSize.Text =
                SelectedDevice is { Width: float w, Height: float h }
                    ? $"{w:F0} × {h:F0} mm"
                    : "尺寸未知 · 按 3:2 显示";
    }

    /// <summary>Rotation is part of the mapping, so it travels with the area settings.</summary>
    private void Rotation_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RotationValue is not null)
            RotationValue.Text = $"{RotationSlider.Value:F0}°";

        if (_loading)
            return;

        _settings.RotationDegrees = RotationSlider.Value;
        SaveSettings();
        UpdateAreaPreview();
    }

    /// <summary>Puts the mapping back to the whole touchpad surface in one click.</summary>
    /// <summary>Pushes the stored area back into the four sliders without re-entering the handlers.</summary>
    private void SyncAreaSlidersFromSettings()
    {
        if (AreaLeftSlider is null)
            return;

        _updatingRange = true;
        try
        {
            AreaLeftSlider.Value = Math.Clamp(_settings.AreaLeft, 0, 99);
            AreaTopSlider.Value = Math.Clamp(_settings.AreaTop, 0, 99);
            AreaWidthSlider.Maximum = Math.Max(5, 100 - AreaLeftSlider.Value);
            AreaHeightSlider.Maximum = Math.Max(5, 100 - AreaTopSlider.Value);
            AreaWidthSlider.Value = Math.Clamp(_settings.AreaWidth, 5, AreaWidthSlider.Maximum);
            AreaHeightSlider.Value = Math.Clamp(_settings.AreaHeight, 5, AreaHeightSlider.Maximum);
            AreaLeftValue.Text = $"{AreaLeftSlider.Value:F0}%";
            AreaTopValue.Text = $"{AreaTopSlider.Value:F0}%";
            AreaWidthValue.Text = $"{AreaWidthSlider.Value:F0}%";
            AreaHeightValue.Text = $"{AreaHeightSlider.Value:F0}%";
        }
        finally
        {
            _updatingRange = false;
        }
    }

    /// <summary>
    /// Fits the kept area to a target aspect ratio, centred, so the mapped region matches a game window or
    /// a common screen shape instead of being a hand-dragged rectangle.
    /// </summary>
    private void ApplyAspectPreset(double? targetAspect, string label)
    {
        if (targetAspect is null || targetAspect <= 0)
        {
            // "fill": keep the whole touchpad.
            _settings.AreaLeft = 0;
            _settings.AreaTop = 0;
            _settings.AreaWidth = 100;
            _settings.AreaHeight = 100;
        }
        else
        {
            var deviceAspect = SelectedDevice is { Width: float w, Height: float h } && w > 0 && h > 0
                ? w / h
                : 16d / 9d;
            var target = targetAspect.Value;

            double widthPercent;
            double heightPercent;
            if (target >= deviceAspect)
            {
                // Wider than the pad: span the full width and letterbox vertically.
                widthPercent = 100;
                heightPercent = deviceAspect / target * 100;
            }
            else
            {
                // Taller than the pad: span the full height and pillarbox horizontally.
                heightPercent = 100;
                widthPercent = target / deviceAspect * 100;
            }

            _settings.AreaWidth = Math.Round(widthPercent, 1);
            _settings.AreaHeight = Math.Round(heightPercent, 1);
            _settings.AreaLeft = Math.Round((100 - _settings.AreaWidth) / 2, 1);
            _settings.AreaTop = Math.Round((100 - _settings.AreaHeight) / 2, 1);
        }

        SyncAreaSlidersFromSettings();
        SaveSettings();
        UpdateAreaPreview();
        FooterStatus.Text = label;
        AppLog.Write($"area preset: {label} -> {_settings.AreaLeft},{_settings.AreaTop} "
            + $"{_settings.AreaWidth}x{_settings.AreaHeight}");
    }

    private void AlignFill_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(null, "已对齐：铺满整块触摸板");

    private void Align16By9_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(16d / 9d, "已对齐：16:9（居中）");

    private void Align4By3_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(4d / 3d, "已对齐：4:3（居中）");

    private void Align1By1_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(1d, "已对齐：1:1（居中）");

    private void AlignGame_Click(object sender, RoutedEventArgs e)
    {
        // The display the pen is mapped to is the one whose shape the aim should match.
        var (_, _, width, height) = MonitorTargets.Resolve(
            _settings.OutputMonitorMode, _settings.OutputMonitorIndex, MonitorLists());
        ApplyAspectPreset(height > 0 ? width / (double)height : 16d / 9d,
            $"已对齐：当前输出显示器的宽高比（{width}×{height}）");
    }

    private void ResetArea_Click(object sender, RoutedEventArgs e)
    {
        _loading = true;
        AreaLeftSlider.Value = 0;
        AreaTopSlider.Value = 0;
        AreaWidthSlider.Maximum = 100;
        AreaHeightSlider.Maximum = 100;
        AreaWidthSlider.Value = 100;
        AreaHeightSlider.Value = 100;
        RotationSlider.Value = 0;
        InvertXCheckBox.IsChecked = false;
        InvertYCheckBox.IsChecked = false;
        _loading = false;

        _settings.AreaLeft = 0;
        _settings.AreaTop = 0;
        _settings.AreaWidth = 100;
        _settings.AreaHeight = 100;
        _settings.RotationDegrees = 0;
        _settings.InvertX = false;
        _settings.InvertY = false;
        SaveSettings();
        UpdateRangeLabels();
        FooterStatus.Text = "已恢复完整触摸板区域。";
    }

    /// <summary>Explains what the chosen output backend will actually do on this machine.</summary>
    /// <summary>
    /// Refreshes the header after a temporary fallback starts or ends. The event that causes it runs on a
    /// worker thread, so this marshals; without it the header kept naming the configured backend.
    /// </summary>
    private void NotifyBackendOverrideChanged()
    {
        if (Dispatcher.CheckAccess())
            UpdateBackendDetail();
        else
            Dispatcher.BeginInvoke(new Action(UpdateBackendDetail));
    }

    private void UpdateBackendDetail()
    {
        if (BackendDetailText is null)
            return;

        if (BackendWarningText is not null)
        {
            var risky = string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
                && string.Equals(_settings.ActivationMode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase);
            BackendWarningBox.Visibility = risky ? Visibility.Visible : Visibility.Collapsed;
            BackendWarningText.Visibility = risky ? Visibility.Visible : Visibility.Collapsed;
            BackendWarningText.Text = "当前是“虚拟数位板 + 总是开启”：整个桌面由虚拟笔驱动，触摸板会被当成数位板，"
                + "菜单里移动就会拖拽。日常使用请把运行模式改成“程序白名单”。";
        }

        // The header must describe what is actually in use, not what the profile asks for: after a temporary
        // fallback those differ, and silently showing the configured backend reads as "it is working".
        HeaderBackendText.Text = _effectiveBackendOverride is not null
            ? "虚拟笔（数位板暂不可用）"
            : string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
                ? "虚拟数位板"
                : "VMulti 虚拟笔";

        if (!string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase))
        {
            BackendDetailText.Text = "当前使用 VMulti 虚拟笔：所有游戏都能收到绝对坐标笔输入，延迟最低；"
                + "lazer 的 Tablet 设置不会出现（它靠内置 OpenTabletDriver 识别设备）。";
            return;
        }

        BackendDetailText.Text = VirtualTabletBackend.TryCheckDriver(out var detail)
            ? "虚拟数位板驱动可用：激活时会临时挂载一块 8 字节报告的虚拟笔数位板，lazer 可识别并按你的区域/旋转设置工作；"
              + "失活立即卸载，桌面不受影响。"
            : detail;
    }

    /// <summary>Fills the "output range" picker with the desktop and every connected display.</summary>
    private void RefreshMonitorChoices()
    {
        if (MonitorCombo is null)
            return;

        var monitors = MonitorTargets.Enumerate();
        MonitorCombo.Items.Clear();
        MonitorCombo.Items.Add(new ComboBoxItem { Content = "整个虚拟桌面（多屏时横跨全部）", Tag = "all" });

        var primary = monitors.FirstOrDefault(m => m.IsPrimary);
        if (primary.Width > 0)
            MonitorCombo.Items.Add(new ComboBoxItem { Content = $"仅主显示器（{primary.Width} × {primary.Height}）", Tag = "primary" });

        for (var i = 0; i < monitors.Count; i++)
        {
            var monitor = monitors[i];
            MonitorCombo.Items.Add(new ComboBoxItem
            {
                Content = "仅 " + monitor.Name,
                Tag = $"index:{i}"
            });
        }

        var wanted = _settings.OutputMonitorMode switch
        {
            "primary" => "primary",
            "index" => $"index:{Math.Clamp(_settings.OutputMonitorIndex, 0, Math.Max(0, monitors.Count - 1))}",
            _ => "all"
        };

        MonitorCombo.SelectedValue = wanted;
        if (MonitorCombo.SelectedIndex < 0)
            MonitorCombo.SelectedIndex = 0;

        if (MonitorDetailText is not null)
            MonitorDetailText.Text = monitors.Count > 1
                ? $"检测到 {monitors.Count} 块显示器。选定范围后，触摸板的整块映射区域都会落在该范围内。"
                : "当前只有一块显示器；接入第二块屏后这里会出现「仅显示器 2」等选项。";
    }

    private void MonitorCombo_Loaded(object sender, RoutedEventArgs e) => RefreshMonitorChoices();

    private void OutputMonitor_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MonitorCombo?.SelectedValue is not string tag)
            return;

        if (tag.StartsWith("index:", StringComparison.OrdinalIgnoreCase))
        {
            _settings.OutputMonitorMode = "index";
            _settings.OutputMonitorIndex = int.TryParse(tag[6..], out var index) ? index : 0;
        }
        else
        {
            _settings.OutputMonitorMode = tag;
            _settings.OutputMonitorIndex = 0;
        }

        _monitorLists = null;
        SaveSettings();
        AppLog.Write($"output monitor: mode={_settings.OutputMonitorMode} index={_settings.OutputMonitorIndex}");
        FooterStatus.Text = "输出范围已更新；触摸板的落点会按新的范围重新计算。";
        UpdateAreaPreview();
    }

    private void OutputBackend_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;

        var tag = (BackendCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "vmulti";
        _settings.OutputBackend = tag;
        SaveSettings();
        UpdateBackendDetail();

        if (_serviceActive)
        {
            StopCapture();
            _receiverStartFailed = false;
            StartBackgroundCapture();
        }
    }

    /// <summary>Pen output options take effect immediately, including while a game is active.</summary>
    private void OutputOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        _settings.TipDownOnContact = TipDownCheckBox.IsChecked == true;
        _settings.SuppressNativeMouseMove = SuppressNativeCheckBox.IsChecked == true;
        _penClicks.Mode = _settings.TipDownOnContact ? PenClickMode.ContactClicks : PenClickMode.MoveOnly;
        SaveSettings();
        AppLog.Write($"output options: tipDown={_settings.TipDownOnContact} "
            + $"suppressNative={_settings.SuppressNativeMouseMove}");

        if (_serviceActive)
        {
            StopCapture();
            _receiverStartFailed = false;
            StartBackgroundCapture();
        }
    }

    private void OptionChanged(object sender, RoutedEventArgs e)    {
        if (_loading)
            return;

        _settings.StartMinimized = StartMinimizedCheckBox.IsChecked == true;
        _settings.InvertX = InvertXCheckBox.IsChecked == true;
        _settings.InvertY = InvertYCheckBox.IsChecked == true;
        SaveSettings();
        UpdateAreaPreview();
    }

    private void StartupCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        var enabled = StartupCheckBox.IsChecked == true;
        try
        {
            StartupManager.SetEnabled(enabled);
            _settings.StartWithWindows = enabled;
            SaveSettings();
            FooterStatus.Text = enabled ? "已启用 Windows 开机自启动。" : "已关闭 Windows 开机自启动。";
        }
        catch (Exception ex)
        {
            _loading = true;
            StartupCheckBox.IsChecked = !enabled;
            _loading = false;
            FooterStatus.Text = "修改开机自启动失败：" + ex.Message;
        }
    }

    private void SaveSettings()
    {
        _settingsDirty = true;

        // Coalesce bursts: dragging a slider fires ValueChanged dozens of times per second, and a save is a
        // directory check, a backup copy, a write and a move - tens of milliseconds of synchronous disk work
        // on the UI thread. The in-memory settings are always current; only the file lags, and Closing
        // flushes it.
        _saveDebounce ??= CreateSaveDebounce();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    private DispatcherTimer CreateSaveDebounce()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            SaveSettingsNow();
        };
        return timer;
    }

    /// <summary>Writes the settings immediately, e.g. when the window is closing.</summary>
    private void SaveSettingsNow()
    {
        _saveDebounce?.Stop();
        try
        {
            SettingsStore.Save(_settings);
            _settingsDirty = false;
        }
        catch (Exception ex)
        {
            // Keep it dirty: the change is still only in memory, and the next tick or the close handler
            // retries. Dropping it silently would roll the user's mapping back without a trace.
            _settingsDirty = true;
            FooterStatus.Text = "保存设置失败，稍后重试：" + ex.Message;
            AppLog.Write("settings save failed (will retry): " + ex);
        }
    }

    /// <summary>
    /// Entry point for starting capture. The virtual tablet backend takes a second or more to attach
    /// (and can take seconds to fail), and doing that on the window thread made it look hung, so the
    /// backend is started on the thread pool and this method resumes on the dispatcher.
    /// </summary>
    private void StartBackgroundCapture()
    {
        // _receiverStartFailed is deliberately not part of this guard: the cooldown timestamp set by
        // the failure path is what paces retries, otherwise one transient error disables input for
        // the rest of the session (which is exactly what happened in the field).
        if ((!_serviceActive && !_testListening) || _receiver is not null || _deviceRemoved)
            return;

        if (SelectedDevice is null)
            return;

        // A listen-only test must never mount the virtual tablet: that is an output device.
        var useTablet = _serviceActive
            && string.Equals(EffectiveBackend, "tablet", StringComparison.OrdinalIgnoreCase);
        if (useTablet && _tablet is null)
        {
            if (_tabletStartInFlight)
                return;

            StartTabletBackendAsync();
            return;
        }

        StartBackgroundCaptureCore();
    }

    /// <summary>Starts the virtual tablet off the UI thread and resumes capture when it is up.</summary>
    private void StartTabletBackendAsync()
    {
        _tabletStartInFlight = true;
        var generation = Interlocked.Increment(ref _sessionGeneration);
        var backend = new VirtualTabletBackend();
        AppLog.Write("tablet backend: starting on a background thread");

        Task.Run(() =>
        {
            var started = false;
            try
            {
                started = backend.Start();
            }
            catch (Exception ex)
            {
                AppLog.Write("tablet backend: start threw " + ex);
            }

            var detail = backend.Detail;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _tabletStartInFlight = false;

                // Drop the result when the session moved on (stopped, restarted, or the user switched
                // back to VMulti while we were attaching): installing it here would mount a device the
                // user no longer asked for, and the frame path prefers the tablet over VMulti.
                var stillWanted = string.Equals(EffectiveBackend, "tablet", StringComparison.OrdinalIgnoreCase);
                if (!_serviceActive || generation != Volatile.Read(ref _sessionGeneration) || !stillWanted)
                {
                    try { backend.Dispose(); } catch { }
                    AppLog.Write("tablet backend: result discarded (session changed or backend switched)");
                    if (_serviceActive)
                        StartBackgroundCaptureCore();
                    return;
                }

                if (started)
                {
                    _tablet = backend;
                    _tabletRetryAttempts = 0;
                    _tabletReattachAttempts = 0;
                    _lastTabletStartFailure = null;
                    if (_effectiveBackendOverride is not null)
                    {
                        _effectiveBackendOverride = null;
                        NotifyBackendOverrideChanged();
                        AppLog.Write("tablet backend is back: the configured backend is in use again");
                    }

                    AppLog.Write("tablet backend: ready (" + detail + ")");
                }
                else
                {
                    _lastTabletStartFailure = detail;
                    try { backend.Dispose(); } catch { }
                    // Say it and mean it: the session really runs on the pen until a retry succeeds, so the
                    // header and the report must be able to show that instead of claiming the configured backend.
                    if (!string.Equals(_settings.OutputBackend, "vmulti", StringComparison.OrdinalIgnoreCase))
                        _effectiveBackendOverride = "vmulti";
                        NotifyBackendOverrideChanged();

                    AppLog.Write("tablet backend unavailable: " + detail + "; using the virtual pen meanwhile");

                    if (_tabletRetryAttempts < 3)
                    {
                        _tabletRetryAttempts++;
                        _tabletRetryAtUtc = DateTime.UtcNow.AddSeconds(5);
                        AppLog.Write($"tablet backend retry {_tabletRetryAttempts}/3 scheduled in 5s");
                    }
                }

                StartBackgroundCaptureCore();
            }));
        });
    }

    private void StartBackgroundCaptureCore()
    {
        // _receiverStartFailed is deliberately not part of this guard: the cooldown timestamp set by
        // the failure path is what paces retries, otherwise one transient error disables input for
        // the rest of the session (which is exactly what happened in the field). A listen-only test
        // also gets through here - it simply opens no output backend.
        if ((!_serviceActive && !_testListening) || _receiver is not null || _deviceRemoved)
            return;

        if (SelectedDevice is not { } device)
            return;

        Interlocked.Exchange(ref _frameCount, 0);
        Interlocked.Exchange(ref _singleFrames, 0);
        Interlocked.Exchange(ref _multiFrames, 0);
        Interlocked.Exchange(ref _emptyFrames, 0);
        Interlocked.Exchange(ref _penWrites, 0);
        _lastStatsFrames = 0;
        _lastStatsPenWrites = 0;
        _statsTimer.Start();

        try
        {
            var outputMessage = "上一轮虚拟笔输出连接失败，请刷新驱动状态后重试。";
            var useTablet = _serviceActive
                && string.Equals(EffectiveBackend, "tablet", StringComparison.OrdinalIgnoreCase);
            if (!_serviceActive)
                outputMessage = "触点测试：只读取触摸板并显示触点，不输出笔输入。";
            // The tablet backend is started asynchronously (see StartBackgroundCapture), so by the
            // time we get here it is either already running or the attempt failed and was recorded.
            if (useTablet && _tablet is { IsRunning: true } runningTablet)
            {
                outputMessage = runningTablet.Detail;
            }
            else if (useTablet)
            {
                useTablet = false;
                outputMessage = _lastTabletStartFailure ?? outputMessage;
            }

            if (_serviceActive && !useTablet && !_vmultiReconnectRequired)
                VMultiOutputDevice.TryOpen(out _vmultiOutput, out outputMessage);

            var outputEnabled = _tablet is { IsRunning: true } || _vmultiOutput is not null;
            if (outputEnabled)
            {
                // A start that worked must clear the previous failure: otherwise a later stop would
                // still report "start failed" and the status card would lie.
                _receiverStartFailed = false;
                _lastReceiverError = null;
            }

            AppLog.Write($"capture start: device={SelectedDevice?.Name} output={outputEnabled} "
                + $"detail={outputMessage} mode={_settings.ActivationMode} tipDown={_settings.TipDownOnContact}");
            var gateRequired = _settings.SuppressNativeMouseMove || useTablet;
            if (outputEnabled && gateRequired && _mouseGate is null)
            {
                _mouseGate = NativeMouseGate.TryInstall(out var gateError);
        if (_mouseGate is not null)
        {
            // Enable it here as well: UpdateActivationStatus() short-circuits when its rendered snapshot did
            // not change, which happens on every restart with identical settings, and then the new hook
            // would sit installed but switched off (measured once as "installed" with zero suppressions).
            _mouseGate.SetEnabled(gateRequired && outputEnabled);
        }
                if (useTablet && !_settings.SuppressNativeMouseMove)
                    AppLog.Write("mouse gate installed (forced): the virtual tablet is an absolute pen and "
                        + "must not be mixed with the touchpad's own relative movement");

                AppLog.Write(_mouseGate is null
                    ? "mouse gate unavailable: " + gateError
                    : "mouse gate installed");
                if (_mouseGate is null)
                    FooterStatus.Text = "鼠标来源过滤不可用，触摸板原生移动会与笔输入叠加：" + gateError;
            }

            // The receiver only reads Raw Input and owns the Ctrl+Alt+F12 emergency toggle.
            // Relative-movement suppression is handled by NativeMouseGate: the upstream low-level
            // hook cannot tell the virtual pen apart from a real mouse, which froze the cursor.
            _receiver = new TouchpadReceiver(device, integration: true, suppressRelative: false);
            _captureStartedAtUtc = DateTimeOffset.UtcNow;
            _lastReceiverError = null;

            // "How long from the game having focus to the pen working" is the number a player feels; keep it.
            if (_activationRequestedAtUtc is { } requested)
            {
                _activationLatencyMs = (DateTimeOffset.UtcNow - requested).TotalMilliseconds;
                _activationRequestedAtUtc = null;
                AppLog.Write($"activation latency: {_activationLatencyMs:F0} ms (focus to pen available)");
            }
            AppLog.Write("verdict at capture start: " + VerdictCodes());

            // A working session is the proof the note was talking about: stop saying it, and record that it
            // was said so the next launch does not start over.
            if (!_settings.FirstRunAcknowledged)
            {
                _settings.FirstRunAcknowledged = true;
                SaveSettings();
            }
            HideFirstRunNote();
            Interlocked.Increment(ref _publishedSessionId);
            using (var self = Process.GetCurrentProcess())
                _captureStartedCpuMs = self.TotalProcessorTime.TotalMilliseconds;

            // A new session is live: clear the "stopping" flag here, on the successful path. It used to be
            // cleared only in the failure handler, so after the first stop it stayed set for the rest of the
            // process - real output failures were logged as teardown noise, the VMulti failure handler never
            // ran, and every frame wrote a log line on the input thread.
            _captureStopping = false;
            _receiver.Frame += Receiver_Frame;
            _receiver.Error += Receiver_Error;
            _receiver.Removed += Receiver_Removed;

            if (outputEnabled)
            {
                var tabletLive = _tablet is { IsRunning: true };
                VMultiStatusText.Text = tabletLive ? "虚拟数位板已挂载" : "兼容 VMulti 已连接";
                VMultiDetailText.Text = outputMessage + " 触摸板单指接触将作为绝对坐标笔输入。当前触摸板不提供真实压感，按下时使用数字笔尖状态。";
                InputPreviewText.Text = "虚拟笔输出已连接。单指移动控制笔尖，抬手时释放。";
                FooterStatus.Text = tabletLive
                    ? "虚拟数位板输出已启动（仅在当前激活状态存在）。"
                    : "绝对坐标虚拟笔输出已启动。";
            }
            else
            {
                var status = VMultiDriverManager.GetStatus();
                VMultiStatusText.Text = _vmultiReconnectRequired ? "虚拟笔输出需要重新连接" : status.Title;
                VMultiDetailText.Text = _vmultiReconnectRequired ? outputMessage : status.Detail;
                InputPreviewText.Text = "后台只读监听已启动；安装并连接兼容 VMulti 后才会输出笔输入。";
                FooterStatus.Text = "后台输入监听已启动，当前仅预览。";
            }
        }
        catch (Exception ex)
        {
            // Drop the half-built receiver properly: it owns a raw-input window, its own thread and the
            // global hotkey, and leaking those makes every later start fail with "hotkey already registered".
            try
            {
                _receiver?.Dispose();
            }
            catch
            {
                // Nothing useful can be done if even disposal throws.
            }

            _receiver = null;
            try { _vmultiOutput?.Dispose(); } catch { }
            _vmultiOutput = null;
        _captureStopping = false;
            try { _tablet?.Dispose(); } catch { }
            _tablet = null;
            _receiverStartFailed = true;

            // A transient failure - another process briefly holding the pen channel, for example -
            // must not disable input until the user restarts the app. Log it once per distinct
            // message and let the watchdog retry after a short cooldown.
            if (!string.Equals(_lastReceiverError, ex.Message, StringComparison.Ordinal))
            {
                _lastReceiverError = ex.Message;
                AppLog.Write("capture start failed: " + ex);
            }

            _receiverRetryAfterUtc = DateTime.UtcNow.AddSeconds(5);
            FooterStatus.Text = "无法启动后台输入监听：" + ex.Message;
        }

        UpdateActivationStatus();
    }

    private void Receiver_Frame(TouchFrame frame)
    {
        var startedTicks = Stopwatch.GetTimestamp();
        try
        {
            Receiver_FrameCore(frame);
        }
        finally
        {
            var elapsedUs = (Stopwatch.GetTimestamp() - startedTicks) * 1_000_000L / Stopwatch.Frequency;
            _frameLatencyMicroseconds[Interlocked.Increment(ref _frameLatencyIndex) & FrameLatencyMask] =
                (int)Math.Min(elapsedUs, int.MaxValue);
        }
    }

    private void Receiver_FrameCore(TouchFrame frame)
    {
        Interlocked.Increment(ref _frameCount);
        var points = frame.Points.ToArray();
        if (points.Length == 0)
            Interlocked.Increment(ref _emptyFrames);

        if (_diagnoseUntil is not null)
        {
            if (points.Length == 0) Interlocked.Increment(ref _diagEmptyFrames);
            else if (points.Length == 1) Interlocked.Increment(ref _diagSingleFrames);
            else Interlocked.Increment(ref _diagMultiFrames);
        }
        var contactCount = frame.ContactCount;
        var output = _vmultiOutput;

        if (_serviceActive && (output is not null || _tablet is { IsRunning: true }))
        {
            try
            {
                if (TouchpadControl.Enabled && contactCount == 1 && points.Length == 1)
                {
                    var mapped = CoordinateMapper.Map(points[0], _settings);
                    var tipDown = _penClicks.OnFrame(mapped.X, mapped.Y);

                    // VMulti/OS absolute input spans the whole virtual desktop, so restricting the pen to
                    // one display means publishing inside that display's share of the desktop. The
                    // virtual tablet keeps the plain 0..1 range: there the game's own Tablet area decides
                    // where on screen the pen lands, and applying the display remap to it would only
                    // shrink the tablet's usable area. The mouse filter has to compare against whichever
                    // position is actually published, otherwise it guards the wrong pixel.
                    var usingTablet = _tablet is { IsRunning: true };
                    var (mappedForOutput, gateMapped) = usingTablet ? (mapped, mapped) : ApplyOutputMonitor(mapped);

                    // Kept for the diagnostic report: raw usage -> normalised -> area-mapped -> published, all
                    // taken from the same contact of the same frame.
                    // The generation is read before the sample is built and re-checked before it is published:
                    // a frame that was already in flight when the session stopped must not resurrect the sample
                    // that stop just cleared, and an old sample must not be tagged with the new session either.
                    var sampleGeneration = Volatile.Read(ref _publishedSessionId);
                    var sample = new PublishedSample(
                        points[0].X, points[0].Y,
                        points[0].RawX, points[0].RawY,
                        mapped.X, mapped.Y,
                        mappedForOutput.X, mappedForOutput.Y,
                        usingTablet ? "tablet" : "vmulti",
                        tipDown, sampleGeneration, _selectedDevicePath,
                        DateTimeOffset.UtcNow);

                    if (!_captureStopping && Volatile.Read(ref _publishedSessionId) == sampleGeneration)
                        Volatile.Write(ref _lastPublished, sample);
                    if (_tablet is { IsRunning: true } tablet)
                    {
                        // The stored pressure is 15-bit (the VMulti pen's range). The tablet report is
                        // 10-bit, so the same number has to be scaled instead of cast, otherwise a
                        // threshold tuned on one backend means something else on the other.
                        _tabletX = (ushort)Math.Round(Math.Clamp(mapped.X, 0d, 1d) * TabletPenReport.MaxX);
                        _tabletY = (ushort)Math.Round(Math.Clamp(mapped.Y, 0d, 1d) * TabletPenReport.MaxY);
                        _tabletHasPosition = true;
                        if (SettingsStore.TraceReports && Environment.TickCount64 - _lastTracedReportTick >= 50)
                        {
                            _lastTracedReportTick = Environment.TickCount64;
                            AppLog.Write($"tablet report: x={_tabletX} y={_tabletY} tip={(tipDown ? 1 : 0)} inRange=1");
                        }

                        tablet.Publish(
                            _tabletX,
                            _tabletY,
                            tipDown,
                            tipDown ? PressureScale.ToTarget(_settings.PenPressure, TabletPenReport.MaxPressure) : (ushort)0);
                    }
                    else
                    {
                        var outX = (ushort)Math.Round(Math.Clamp(mappedForOutput.X, 0d, 1d) * 32767d);
                        var outY = (ushort)Math.Round(Math.Clamp(mappedForOutput.Y, 0d, 1d) * 32767d);
                        output!.SendPen(outX, outY, tipDown, tipDown ? (ushort)_settings.PenPressure : (ushort)0);
                    }
                    TouchpadControl.NotifyAbsoluteOutput();
                    UpdateGate(gateMapped);
                    _lastPenWriteTick = Environment.TickCount64;
                    _penHeldStale = false;
                    Interlocked.Increment(ref _singleFrames);
                    Interlocked.Increment(ref _penWrites);
                }
                else
                {
                    _penClicks.TryEndContact(out _, out _);
                    if (_tablet is { IsRunning: true } tabletOnLift && _tabletHasPosition)
                        tabletOnLift.Hover(_tabletX, _tabletY);
                    else
                    {
                        _tablet?.Release();
                        if (SettingsStore.TraceReports)
                            AppLog.Write("tablet report: out of range");
                    }

                    output?.Release();
                    _mouseGate?.ReleasePen();
                    if (contactCount > 1)
                        Interlocked.Increment(ref _multiFrames);
                }
            }
            catch (Exception ex)
            {
                // A teardown that races a frame is not a backend failure: reporting it as one would set
                // _vmultiReconnectRequired and disable VMulti for the rest of the session.
                if (_captureStopping)
                    AppLog.Write("frame dropped during capture stop: " + ex.GetType().Name);
                else
                    Dispatcher.BeginInvoke(new Action(() => HandleVMultiOutputFailure(ex)));
            }
        }

        // The preview is a picture of what the finger is doing, so showing the newest sample is enough.
        // Posting one work item per frame (up to several hundred per second) kept the UI thread busy even
        // while the window was hidden; now at most one render is queued and nothing is posted when nobody
        // can see the result.
        _pendingPreview = new PreviewFrame(points, contactCount);

        // Rate limit to roughly one render per display frame, and never render for a window nobody can see
        // (minimised windows still report IsVisible, and AlwaysOn keeps frames coming while the app is up).
        // Only the UI-thread-maintained mirror is read here: the receiver runs on its own thread and must
        // not touch WPF state (reading WindowState from here throws).
        if (!_previewVisible || _previewPostPending)
            return;

        var now = Environment.TickCount64;
        if (now - _lastPreviewRender < 16)
        {
            // Throttled. Schedule one trailing render, otherwise a lift frame that lands inside the window is
            // dropped and the preview keeps showing a finger that is no longer there.
            ScheduleTrailingPreview();
            return;
        }

        _previewPostPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _previewPostPending = false;
            var latest = _pendingPreview;
            if (_receiver is null || latest is null || !IsVisible || IsMinimized)
                return;

            _lastPreviewRender = Environment.TickCount64;
            UpdateAreaPreviewDot(latest.Points, latest.Contacts);

            if (DeviceTestTab.IsSelected)
                UpdateTouchPreview(latest.Points, latest.Contacts);
        }));
    }

    /// <summary>Moves the white dot on the mapping preview to the current single-finger position.</summary>
    private void UpdateAreaPreviewDot(IReadOnlyList<TouchPoint> points, uint contactCount)
    {
        if (AreaPreviewTouchDot is null)
            return;

        if (contactCount != 1 || points.Count != 1)
        {
            AreaPreviewTouchDot.Visibility = Visibility.Collapsed;
            return;
        }

        const double dotRadius = 6;
        var nx = Math.Clamp(points[0].X / 65535d, 0d, 1d);
        var ny = Math.Clamp(points[0].Y / 65535d, 0d, 1d);
        System.Windows.Controls.Canvas.SetLeft(AreaPreviewTouchDot,
            _previewSurfaceX + (nx * _previewSurfaceWidth) - dotRadius);
        System.Windows.Controls.Canvas.SetTop(AreaPreviewTouchDot,
            _previewSurfaceY + (ny * _previewSurfaceHeight) - dotRadius);
        AreaPreviewTouchDot.Visibility = Visibility.Visible;
    }

    /// <summary>Percentile of the frame-handling time over the last 256 frames, in microseconds.</summary>
    private int FrameLatencyPercentile(double fraction)
    {
        var values = new List<int>(256);
        foreach (var value in _frameLatencyMicroseconds)
        {
            if (value > 0)
                values.Add(value);
        }

        if (values.Count == 0)
            return 0;

        values.Sort();
        var index = (int)Math.Round((values.Count - 1) * fraction);
        return values[Math.Clamp(index, 0, values.Count - 1)];
    }

    /// <summary>Keeps the source filter aligned with the exact pixel position the pen was sent to.</summary>
    /// <summary>Severity of one checklist row: 0 good, 1 worth knowing, 2 needs action.</summary>
    private sealed record CheckRow(int Level, string Text);

    private void RefreshChecklist_Click(object sender, RoutedEventArgs e) => UpdateChecklist(force: true);

    /// <summary>
    /// Starts or stops a listen-only touch test. It is deliberately independent of the activation mode: the
    /// receiver runs and the preview follows the finger, but no output backend is opened and the mouse
    /// filter stays off, so testing a touchpad can never make the pointer behave differently.
    /// </summary>
    private void ToggleTouchTest_Click(object sender, RoutedEventArgs e)
    {
        _testListening = !_testListening;
        AppLog.Write(_testListening ? "touch test: listening (preview only)" : "touch test: stopped");

        if (_testListening)
        {
            _deviceRemoved = false;
            _receiverStartFailed = false;
            _receiverRetryAfterUtc = DateTime.MinValue;
            StartBackgroundCapture();
        }
        else if (!_serviceActive)
        {
            StopCapture();
        }

        UpdateTouchTestButton();
        UpdateChecklist(force: true);
        UpdateActivationStatus();
    }

    private void UpdateTouchTestButton()
    {
        if (TouchTestButton is null)
            return;

        TouchTestButton.Content = _testListening ? "停止触点测试" : "开始触点测试";
        TouchTestButton.Style = (Style)FindResource(_testListening ? "PrimaryButton" : "BaseButton");
    }

    /// <summary>Stops a test session when the page is left, so nothing keeps listening in the background.</summary>
    private void StopTouchTestIfIdle()
    {
        if (!_testListening)
            return;

        _testListening = false;
        AppLog.Write("touch test: stopped because the page was left");
        if (!_serviceActive)
            StopCapture();

        UpdateTouchTestButton();
    }



    /// <summary>
    /// TabControl realises its content lazily, so the first refresh of this page happens when the user
    /// opens it rather than when the state machine last changed.
    /// </summary>
    private void DeviceTestTab_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        // Hiding to the tray must not silently end a running test: only leaving the page does. The tab
        // keeps its state, so the user comes back to a live test instead of a frozen one.
        if (e.NewValue is not true)
            return;

        UpdateTouchTestButton();
        UpdateChecklist(force: true);
        UpdateTouchCanvasSize();
    }

    /// <summary>Fits the touch-test canvas to the selected touchpad's real proportions.</summary>
    private void UpdateTouchCanvasSize()
    {
        if (TouchCanvas is null)
            return;

        const double maxWidth = 420;
        const double maxHeight = 236;

        var hasSize = SelectedDevice is { Width: float deviceWidth, Height: float deviceHeight }
                      && deviceWidth > 0 && deviceHeight > 0;
        var aspect = hasSize ? SelectedDevice!.Width!.Value / SelectedDevice.Height!.Value : 16d / 9d;

        var width = Math.Min(maxWidth, maxHeight * aspect);
        var height = width / aspect;
        if (height > maxHeight)
        {
            height = maxHeight;
            width = height * aspect;
        }

        TouchCanvas.Width = Math.Round(width);
        TouchCanvas.Height = Math.Round(height);

        if (TouchScaleText is not null)
            TouchScaleText.Text = hasSize
                ? $"按触摸板真实比例显示：{SelectedDevice!.Width:F0} × {SelectedDevice.Height:F0} mm（{aspect:F2}:1）。把手指放上去移动，圆点应跟随手指位置。"
                : "触摸板尺寸未知，画布按 16:9 显示。把手指放上去移动，圆点应跟随手指位置。";
    }

    /// <summary>
    /// Rebuilds the "what should I do" list next to the touch test. Every row is derived from state the
    /// window already knows, so the user does not have to interpret logs or guess why input is missing.
    /// </summary>
    private void UpdateChecklist(bool force = false)
    {
        if (ChecklistPanel is null || ChecklistSummary is null)
            return;

        var rows = new List<CheckRow>();

        // 1. Device
        var deviceCount = _devices.Count;
        if (SelectedDevice is { } device)
        {
            rows.Add(new CheckRow(0, deviceCount > 1
                ? $"已选择「{device.Name}」（共发现 {deviceCount} 个触摸板，可在「手感」页切换）"
                : $"已选择「{device.Name}」"));
        }
        else if (deviceCount == 0)
        {
            rows.Add(new CheckRow(2, "没有发现可读取的 Precision Touchpad：检查触摸板在设备管理器里是否正常、是否被其他程序独占。"));
        }
        else
        {
            rows.Add(new CheckRow(2, $"发现 {deviceCount} 个触摸板但都没有选中，请到「手感」页选择一个。"));
        }

        // 2. Output backend
        var tabletSelected = string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase);
        if (tabletSelected)
        {
            if (VirtualTabletBackend.ClientPath is null)
                rows.Add(new CheckRow(2, "已选虚拟数位板后端，但没找到 usbip.exe：先运行 tools\\install-virtual-tablet.ps1 安装驱动，或切回 VMulti。"));
            else if (_tablet is { IsRunning: true })
                rows.Add(new CheckRow(0, "虚拟数位板已挂载，lazer 的 Tablet 设置可用。"));
            else
                rows.Add(new CheckRow(1, "虚拟数位板尚未挂载：它只在白名单里的程序（例如 osu!.exe）处于前台时挂载。"));
        }
        else if (_vmultiOutput is not null)
        {
            rows.Add(new CheckRow(0, "VMulti 虚拟笔已连接。"));
        }
        else
        {
            rows.Add(new CheckRow(2, "没有连上兼容的 VMulti 虚拟笔：点「输出 → 刷新并重连」，或改用虚拟数位板后端。"));
        }

        // 3. Activation mode
        var mode = ActivationPolicy.Normalize(_settings.ActivationMode);
        if (mode == ActivationPolicy.AlwaysOff)
            rows.Add(new CheckRow(2, "运行模式是「总是关闭」：软件不会输出任何笔输入。"));
        else if (mode == ActivationPolicy.Whitelist && _settings.WhitelistApplications.Count == 0)
            rows.Add(new CheckRow(2, "白名单是空的：任何程序都不会触发输出，请添加游戏或改用「总是开启」。"));
        else if (mode == ActivationPolicy.AlwaysOn)
            rows.Add(new CheckRow(1, "运行模式是「总是开启」：桌面上的任何程序都会收到笔输入，菜单里移动可能变成拖拽。"));
        else
            rows.Add(new CheckRow(0, $"运行模式：{ActivationModeLabel(_settings.ActivationMode)}，只在命中前台程序时输出。"));

        // 3.5 Multi-monitor: an "all displays" range stretches the aim across every screen
        if (_settings.OutputMonitorMode is null or "all" || _settings.OutputMonitorMode.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var monitors = MonitorLists();
            if (monitors.Count > 1 && !tabletSelected)
                rows.Add(new CheckRow(1,
                    $"接了 {monitors.Count} 块显示器，当前输出范围是「整个虚拟桌面」：笔会横跨全部屏幕，"
                    + "瞄准范围被拉伸。如果只在其中一块上游戏，请在「输出 → 输出范围」里选定那一块。"));
        }

        // 4. Click behaviour
        rows.Add(_settings.TipDownOnContact
            ? new CheckRow(0, "点击方式：单指接触即点击（按下笔尖）。")
            : new CheckRow(1, "点击方式：仅移动，触摸不会点击。想用触摸板点按，请在「输出」页打开「单指接触即点击」。"));

        // 5. Native input filter
        var filterRunning = _mouseGate is not null;
        if (string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase))
        {
            rows.Add(filterRunning
                ? new CheckRow(0, "虚拟数位板是绝对笔，鼠标过滤正在运行：触摸板的相对移动不会和它抢光标。")
                : new CheckRow(_receiver is null ? 1 : 2, _receiver is null
                    ? "虚拟数位板是绝对笔，鼠标过滤会在开始采集时自动启用。"
                    : "虚拟数位板已选定，但鼠标过滤没有在运行：触摸板的相对移动可能和绝对笔抢光标。"));
        }
        else
        {
            // The setting decides; the hook only exists while a session runs, so "not running right now" must
            // not read as "you should turn it on" when it already is.
            rows.Add(_settings.SuppressNativeMouseMove
                ? new CheckRow(0, filterRunning
                    ? "已过滤触摸板自身的相对鼠标移动，避免和绝对笔互相拉扯。"
                    : "过滤已开启，会在开始采集时生效。")
                : new CheckRow(1, "未过滤触摸板自身的相对鼠标移动：指针可能被两路输入同时推动，建议打开过滤。"));
        }

        // 6. Area
        var kept = _settings.AreaWidth / 100d * _settings.AreaHeight / 100d;
        if (kept < 0.3)
            rows.Add(new CheckRow(1, $"保留的映射区域只有整块触摸板的 {kept * 100:F0}%：如果指针够不到屏幕边缘，请调大区域或按「铺满」。"));
        else if (_settings.RotationDegrees != 0)
            rows.Add(new CheckRow(0, $"映射区域已旋转 {_settings.RotationDegrees:F0}°。"));

        // 7. Live input evidence
        var frames = Interlocked.Read(ref _frameCount);
        var writes = Interlocked.Read(ref _penWrites);
        var outputLive = _vmultiOutput is not null || _tablet is { IsRunning: true };
        if (_receiver is null)
        {
            rows.Add(new CheckRow(1, "当前没有在监听触摸板（未激活）。把游戏窗口切到前台，或临时改成「总是开启」即可看到实时触点。"));
        }
        else if (frames == 0)
        {
            rows.Add(new CheckRow(1, "监听已启动，但还没收到触点：把手指放到触摸板上移动一下。"));
        }
        else if (_testListening && !outputLive)
        {
            rows.Add(new CheckRow(0, $"触点测试中：已收到 {frames} 帧触点（本次测试不输出笔）。"));
        }
        else if (writes == 0)
        {
            rows.Add(new CheckRow(1, $"收到 {frames} 帧触点但没有输出笔：多半是多指接触（会被立即抬笔），请用单指。"));
        }
        else
        {
            rows.Add(new CheckRow(0, $"正在输出：{frames} 帧触点 / {writes} 次笔写入。"));
        }

        // 8. Another physical tablet competes with the virtual one inside lazer
        if (tabletSelected && FindForeignPen() is { } foreign)
            rows.Add(new CheckRow(1, $"检测到外接数位板（{foreign}）：lazer 的内嵌 OTD 会优先使用它，想在游戏里用虚拟数位板请先拔掉外接板。"));

        var problems = rows.Count(r => r.Level == 2);
        var notes = rows.Count(r => r.Level == 1);
        var summary = problems > 0
            ? $"有 {problems} 项需要处理，" + (notes > 0 ? $"另有 {notes} 项提示。" : "其余正常。")
            : notes > 0
                ? $"链路可用，有 {notes} 项提示供参考。"
                : "链路正常：设备、输出与模式都匹配。";

        var signature = summary + "|" + string.Join("|", rows.Select(r => r.Level + r.Text));
        if (!force && signature == _checklistSignature)
            return;

        _checklistSignature = signature;
        ChecklistSummary.Text = summary;
        ChecklistPanel.Children.Clear();

        foreach (var row in rows)
        {
            var line = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
            var dot = new System.Windows.Shapes.Ellipse
            {
                Width = 8,
                Height = 8,
                Margin = new Thickness(0, 5, 8, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Fill = row.Level switch
                {
                    0 => OkDotBrush,
                    1 => PauseDotBrush,
                    _ => AccentDotBrush
                }
            };
            var text = new TextBlock
            {
                Text = row.Text,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 330,
                Foreground = row.Level switch
                {
                    0 => OkTextBrush,
                    1 => PauseTextBrush,
                    _ => AccentDotBrush
                }
            };
            line.Children.Add(dot);
            line.Children.Add(text);
            ChecklistPanel.Children.Add(line);
        }
    }

    /// <summary>
    /// Name of a non-virtual HID pen/tablet currently present, or null. Cached briefly because it needs a
    /// HID enumeration and the checklist is refreshed on every state change.
    /// </summary>
    private string? FindForeignPen()
    {
        var now = Environment.TickCount64;
        if (_externalTabletCache is { } cached && now - cached.AtTicks < 30_000)
            return cached.Summary;

        string? found = null;
        try
        {
            foreach (var hid in HidDeviceEnumerator.Enumerate().Where(d => d.HasPenCollection))
            {
                // 0x172F is our virtual tablet, 0x00FF is the VMulti pen: neither is a physical device.
                if (hid.VendorId is 0x172F or 0x00FF)
                    continue;

                found = $"{hid.ProductName}（{hid.VendorId:X4}:{hid.ProductId:X4}）";
                break;
            }
        }
        catch
        {
            // Enumeration is best effort; a failure must not disturb the checklist.
        }

        _externalTabletCache = (now, found);
        return found;
    }

    /// <summary>
    /// Maps a pen position inside the kept area onto the configured display. Returns the value to publish
    /// and the value the mouse-filter should compare against (both in desktop-normalised space).
    /// </summary>
    private ((double X, double Y) Output, (double X, double Y) Gate) ApplyOutputMonitor((double X, double Y) mapped)
    {
        var mode = _settings.OutputMonitorMode;
        if (string.IsNullOrEmpty(mode) || mode.Equals("all", StringComparison.OrdinalIgnoreCase))
            return (mapped, mapped);

        var (vx, vy, vw, vh) = PointerInterop.VirtualScreen();
        var (tx, ty, tw, th) = MonitorTargets.Resolve(mode, _settings.OutputMonitorIndex, MonitorLists());

        var x = ((tx - vx) + (mapped.X * tw)) / Math.Max(1d, vw);
        var y = ((ty - vy) + (mapped.Y * th)) / Math.Max(1d, vh);
        return ((Math.Clamp(x, 0d, 1d), Math.Clamp(y, 0d, 1d)), (Math.Clamp(x, 0d, 1d), Math.Clamp(y, 0d, 1d)));
    }

    private IReadOnlyList<MonitorTarget>? _monitorLists;

    private IReadOnlyList<MonitorTarget> MonitorLists() => _monitorLists ??= MonitorTargets.Enumerate();

    private void UpdateGate((double X, double Y) mapped)
    {
        var gate = _mouseGate;
        if (gate is null)
            return;

        // Pen-only mode is deliberately not guessed from the foreground process name: the
        // measurement in docs/VIRTUAL-PEN-PROTOCOL.md shows a pointer-aware window receives zero
        // promoted events in the first place, so the mode is unnecessary there, while a name
        // heuristic could quietly swallow real clicks anywhere else. The capability stays in
        // MouseGatePolicy (and its tests) for a future explicit setting.
        gate.SetPenOnlyMode(false);

        var (originX, originY, width, height) = PointerInterop.VirtualScreen();
        var screenX = originX + (int)Math.Round(Math.Clamp(mapped.X, 0d, 1d) * Math.Max(1, width - 1));
        var screenY = originY + (int)Math.Round(Math.Clamp(mapped.Y, 0d, 1d) * Math.Max(1, height - 1));
        gate.UpdatePen(screenX, screenY, wroteReport: true);
    }

    private void DisposeMouseGate()
    {
        try { _mouseGate?.Dispose(); } catch { }
        _mouseGate = null;
    }

    /// <summary>
    /// Writes a compact session snapshot every couple of seconds while capture is running, so a
    /// single real finger touch leaves provable evidence (frames parsed, pen reports written, how
    /// many native mouse moves the filter kept out) without attaching a debugger.
    /// </summary>
    private void StatsTimer_Tick(object? sender, EventArgs e)
    {
        UpdateLiveHint();

        if (_diagnoseUntil is { } diagnoseUntil && DateTimeOffset.UtcNow >= diagnoseUntil)
            CompleteDiagnoseWindow();

        if (_receiver is null)
            return;

        // The emergency toggle (Ctrl+Alt+F12) flips a flag inside the receiver rather than a stored
        // setting, so leaving a trace here is the only way to see from the log that it happened.
        if (TouchpadControl.Enabled != _lastTouchpadEnabled)
        {
            _lastTouchpadEnabled = TouchpadControl.Enabled;
            AppLog.Write(_lastTouchpadEnabled
                ? "touchpad mapping enabled (Ctrl+Alt+F12)"
                : "touchpad mapping paused (Ctrl+Alt+F12)");

            // The toggle lives in the receiver, so nothing else tells the window to redraw; without
            // this the header keeps claiming it is working while output is paused.
            UpdateActivationStatus();
        }

        CheckStaleContact();
        CheckTabletAttachment();

        if (_tabletRetryAtUtc != DateTime.MinValue && DateTime.UtcNow >= _tabletRetryAtUtc)
        {
            _tabletRetryAtUtc = DateTime.MinValue;
            

            AppLog.Write("retrying the virtual tablet backend");
            StopCapture();
            EvaluateActivationState();
            return;
        }

        var frames = Interlocked.Read(ref _frameCount);
        var penWrites = Interlocked.Read(ref _penWrites);
        if (frames == _lastStatsFrames && penWrites == _lastStatsPenWrites)
            return;

        _lastStatsFrames = frames;
        _lastStatsPenWrites = penWrites;
        AppLog.Write($"latency: frame p50={FrameLatencyPercentile(0.50)}us p95={FrameLatencyPercentile(0.95)}us");
        AppLog.Write($"stats: frames={frames} single={Interlocked.Read(ref _singleFrames)} "
            + $"multi={Interlocked.Read(ref _multiFrames)} penWrites={penWrites} "
            + $"gateSuppressed={GateCount(_mouseGate?.SuppressedCount)} gatePassed={GateCount(_mouseGate?.PassedCount)} gatePromoted={GateCount(_mouseGate?.PromotedCount)} gateAwayFromPen={GateCount(_mouseGate?.SuppressedAwayFromPen)} gatePromotedButtons={GateCount(_mouseGate?.SuppressedPromotedButton)} gateAtPen={GateCount(_mouseGate?.PassedAtPenCount)}");
    }

    /// <summary>How long a held pen may go without a frame before it is lifted defensively.</summary>
    private const int StaleContactMilliseconds = 1000;

    /// <summary>
    /// A precision touchpad has no hover state, so a dropped frame stream (driver hiccup, session
    /// switch, device removal) would otherwise leave the pen pressed forever. If no frame has written
    /// for a second, lift the pen; the next real frame brings it straight back.
    /// </summary>
    private void CheckStaleContact()
    {
        if (_penHeldStale || Interlocked.Read(ref _penWrites) == 0)
            return;

        var idle = Environment.TickCount64 - Volatile.Read(ref _lastPenWriteTick);
        if (idle < StaleContactMilliseconds)
            return;

        _penHeldStale = true;
        try
        {
            if (_tablet is { IsRunning: true } tablet && _tabletHasPosition)
                tablet.Hover(_tabletX, _tabletY);
            else
                _tablet?.Release();
        }
        catch { }
        try { _vmultiOutput?.Release(); } catch { }
        _mouseGate?.ReleasePen();
        _penClicks.TryEndContact(out _, out _);
        AppLog.Write($"stale contact: no frame for {idle} ms, pen lifted");
    }

    /// <summary>
    /// Notices that the USB/IP client dropped its session (the device was detached underneath us) and
    /// tears the session down so the retry logic re-attaches instead of publishing into a dead device.
    /// </summary>
    private void CheckTabletAttachment()
    {
        if (_tablet is not { } tablet)
            return;

        var running = tablet.IsRunning;
        if (running)
        {
            _tabletReattachAttempts = 0;
            return;
        }

        _tabletReattachAttempts++;
        if (_tabletReattachAttempts > MaxTabletReattachAttempts)
        {
            AppLog.Write($"virtual tablet still detached after {MaxTabletReattachAttempts} attempts; "
                + "falling back to the virtual pen and retrying the tablet in 60s");
            _receiverStartFailed = true;

            // Latch it, but only for a minute and with a usable backend in the meantime: latching for ever left
            // the user with no pen output at all, and the 250 ms watchdog could not be told apart from an
            // endless attach/detach loop without some delay.
            if (!string.Equals(_settings.OutputBackend, "vmulti", StringComparison.OrdinalIgnoreCase))
            {
                // Deliberately NOT saved: a driver that is temporarily busy must not rewrite the user's choice.
                _effectiveBackendOverride = "vmulti";
                AppLog.Write("virtual tablet unavailable: using the virtual pen for now "
                    + "(the configured backend is unchanged and is retried in 60s)");
            }

            _receiverRetryAfterUtc = DateTime.UtcNow.AddSeconds(60);
            StopCapture();
            UpdateActivationStatus();
            return;
        }

        AppLog.Write($"virtual tablet detached externally (attempt {_tabletReattachAttempts}/"
            + $"{MaxTabletReattachAttempts}); stopping capture to re-attach");
        _receiverStartFailed = false;
        _receiverRetryAfterUtc = DateTime.UtcNow.AddSeconds(2 * _tabletReattachAttempts);
        StopCapture();
        UpdateActivationStatus();
    }

    private void HandleVMultiOutputFailure(Exception exception)    {
        if (_vmultiReconnectRequired)
            return;

        _vmultiReconnectRequired = true;
        _receiverStartFailed = true;
        StopCapture();
        AppLog.Write("output failure: " + exception);
        VMultiStatusText.Text = "虚拟笔输出发生错误";
        VMultiDetailText.Text = exception.Message + " 已停止输入监听并释放笔状态；请检查驱动后手动刷新。";
        FooterStatus.Text = "虚拟笔输出失败，已停止监听并恢复原生触摸板行为。";
        UpdateActivationStatus();
    }

    private void UpdateTouchPreview(IReadOnlyList<TouchPoint> points, uint contactCount)
    {
        var activeIds = points.Select(point => point.Id).ToHashSet();
        foreach (var staleId in _touchDots.Keys.Where(id => !activeIds.Contains(id)).ToArray())
        {
            TouchCanvas.Children.Remove(_touchDots[staleId]);
            _touchDots.Remove(staleId);
        }

        if (points.Count == 0)
        {
            InputPreviewText.Text = contactCount > 0
                ? $"检测到 {contactCount} 个触点，但当前帧没有活动触点。"
                : "当前无触点。";
            return;
        }

        var details = new List<string>();
        (TouchPoint Point, double X, double Y)? single = null;

        foreach (var point in points)
        {
            if (!_touchDots.TryGetValue(point.Id, out var dot))
            {
                dot = new Ellipse
                {
                    Width = 18,
                    Height = 18,
                    Fill = TouchBrushes[(int)(point.Id % (uint)TouchBrushes.Length)],
                    IsHitTestVisible = false
                };
                _touchDots.Add(point.Id, dot);
                TouchCanvas.Children.Add(dot);
            }

            var mapped = CoordinateMapper.Map(point, _settings);
            var maxX = Math.Max(0, TouchCanvas.ActualWidth - dot.Width);
            var maxY = Math.Max(0, TouchCanvas.ActualHeight - dot.Height);
            Canvas.SetLeft(dot, Math.Clamp(mapped.X * maxX, 0, maxX));
            Canvas.SetTop(dot, Math.Clamp(mapped.Y * maxY, 0, maxY));

            details.Add($"#{point.Id}: {mapped.X * 100:F1}%, {mapped.Y * 100:F1}%");
            if (points.Count == 1)
                single = (point, mapped.X, mapped.Y);
        }

        if (single is { } value && contactCount <= 1)
        {
            InputPreviewText.Text =
                $"原始：{value.Point.X}, {value.Point.Y}    映射：{value.X * 100:F1}%, {value.Y * 100:F1}%";
        }
        else
        {
            InputPreviewText.Text =
                $"活动触点：{points.Count} / {contactCount}    " + string.Join("  ·  ", details);
        }
    }

    private void ClearTouchDots()
    {
        foreach (var dot in _touchDots.Values)
            TouchCanvas.Children.Remove(dot);
        _touchDots.Clear();
    }

    /// <summary>Flattens the live state for the analyzer; the rules themselves live in Core and are tested.</summary>
    private DiagnosticFacts BuildLiveFacts(bool sampleStale = false)
    {
        var devices = _devices;
        var rejected = TouchpadDiscovery.Rejected;

        return new DiagnosticFacts
        {
            RegistrationAttempted = TouchpadReceiver.LastRegistration.Attempted,
            RegistrationSucceeded = TouchpadReceiver.LastRegistration.Succeeded,
            RegistrationWin32Error = TouchpadReceiver.LastRegistration.Win32Error,

            Capturing = _receiver is not null,
            ActivationMode = _settings.ActivationMode,
            ServiceActive = _serviceActive,
            TestListening = _testListening,
            EmergencyPaused = !TouchpadControl.Enabled,
            ReceiverStartupError = _lastReceiverError,
            LastInputError = _lastInputError,

            DevicesAccepted = devices.Count,
            DevicesRejected = (int)(TouchpadDiscovery.HidDevices - TouchpadDiscovery.Accepted),
            // Prefer a device that got past the usage-page check: those are digitizers that failed later,
            // which is far more informative than a mouse being rejected for not being a touchpad.
            FirstRejectionReason = rejected.FirstOrDefault(r => !r.Reason.StartsWith("usage page", StringComparison.Ordinal))?.Reason
                ?? rejected.FirstOrDefault()?.Reason,

            OutputBackend = _settings.OutputBackend,
            VirtualTabletRunning = _tablet is { IsRunning: true },
            UsbIpClientFound = VirtualTabletBackend.ClientPath is not null,

            CaptureSeconds = _captureStartedAtUtc is { } started
                ? Math.Max(0, (DateTimeOffset.UtcNow - started).TotalSeconds)
                : 0,
            // Session-scoped on purpose: the per-device counters live for the whole process, so using them
            // here made a session that had not received anything yet look like "decoded frames, no contacts".
            RawReports = Interlocked.Read(ref _frameCount),
            FramesDecoded = Interlocked.Read(ref _frameCount),
            FramesWithNoContacts = Interlocked.Read(ref _emptyFrames),
            HandleMismatchDrops = devices.Sum(device => device.HandleMismatchDrops),
            NoMatchingSlots = devices.Sum(device => device.NoMatchingSlots),
            NoContactCountValue = devices.Sum(device => device.NoContactCountValue),
            SlotValueMissing = devices.Sum(device => device.SlotValueMissing),
            DeclaredCountMismatches = devices.Sum(device => device.Frames.DeclaredCountMismatches),
            PenWrites = Interlocked.Read(ref _penWrites),
            HasConfidenceField = devices.Any(device =>
                device.Fields.Any(field => field.Page == 0x0D && field.Usage == 0x47 && field.Button)),

            SampleStale = sampleStale,
            EffectiveBackend = EffectiveBackend,
            GateAvailable = _mouseGate is not null,
            GateAwayFromPen = _mouseGate?.SuppressedAwayFromPen ?? -1,
            GatePromotedButtons = _mouseGate?.SuppressedPromotedButton ?? -1,
            GateAtPen = _mouseGate?.PassedAtPenCount ?? -1
        };
    }

    /// <summary>
    /// Shows the most important verdict on the first page while the app runs. A report is only generated once
    /// someone suspects a problem; this makes the software say it out loud instead.
    /// </summary>
    private void UpdateLiveHint()
    {
        if (LiveHintText is null)
            return;

        var findings = WithDiagnoseFinding(DiagnosticAnalyzer.Analyze(BuildLiveFacts()));
        UpdateHeaderStatus(DiagnosticAnalyzer.OverallStatus(findings));
        var top = DiagnosticAnalyzer.TopForHint(findings);

        if (top is null)
        {
            if (LiveHintText.Visibility != Visibility.Collapsed)
            {
                LiveHintText.Visibility = Visibility.Collapsed;
                LiveHintText.Text = "";
                LiveHintAction.Visibility = Visibility.Collapsed;
                _liveHintAction = null;
            }
            return;
        }

        var text = top.Severity == DiagnosticAnalyzer.High ? "需要处理：" + top.Message : "注意：" + top.Message;
        if (LiveHintText.Text != text)
        {
            LiveHintText.Text = text;
            AppLog.Write($"verdict changed: {top.Severity}/{top.Code}");
        }
        if (LiveHintText.Visibility != Visibility.Visible)
            LiveHintText.Visibility = Visibility.Visible;

        // Offer the fix itself, not just advice about it.
        _liveHintAction = top.Action;
        var label = _liveHintAction switch
        {
            Actions.ResumeInput => "恢复输入",
            Actions.RescanDevices => "重新扫描设备",
            Actions.StartTouchTest => "开启触点测试",
            Actions.SwitchToTablet => VirtualTabletBackend.ClientPath is null ? "安装驱动并切换" : "切到虚拟数位板",
            Actions.SwitchToVirtualPen => "切回虚拟笔",
            Actions.OpenReport => "查看详细报告",
            Actions.CopyDiagnoseSummary => "复制这段结论",
            _ => null
        };

        if (label is null)
        {
            if (LiveHintAction.Visibility != Visibility.Collapsed)
                LiveHintAction.Visibility = Visibility.Collapsed;
            return;
        }

        if (LiveHintAction.Content as string != label)
            LiveHintAction.Content = label;
        if (LiveHintAction.Visibility != Visibility.Visible)
            LiveHintAction.Visibility = Visibility.Visible;
    }

    private void LiveHintAction_Click(object sender, RoutedEventArgs e)
    {
        // Deliberately not recomputed here: if the state moved between rendering and clicking, the button
        // must still do what its label said.
        var action = _liveHintAction;
        _liveHintAction = null;

        switch (action)
        {
            case Actions.ResumeInput:
                TouchpadControl.Enabled = true;
                break;

            case Actions.RescanDevices:
                RefreshDevices();
                break;

            case Actions.StartTouchTest:
                if (!_testListening)
                    ToggleTouchTest_Click(this, new RoutedEventArgs());
                break;

            case Actions.CopyDiagnoseSummary:
                CopyDiagnoseSummary();
                break;

            // With the driver present the combo is the one path that updates the setting, the checklist and
            // the capture state; without it, the same button has to start the install flow instead.
            case Actions.SwitchToTablet:
                if (VirtualTabletBackend.ClientPath is null)
                    InstallDriver_Click(this, new RoutedEventArgs());
                else
                    BackendCombo.SelectedValue = "tablet";
                break;

            case Actions.SwitchToVirtualPen:
                BackendCombo.SelectedValue = "vmulti";
                break;

            // The evidence lives in the report, so the button takes the reader there instead of guessing.
            case Actions.OpenReport:
                DeviceTestTab.IsSelected = true;
                GenerateReport_Click(this, new RoutedEventArgs());
                break;
        }

        AppLog.Write("live hint action: " + action);
        UpdateLiveHint();
    }

    private static string FormatVerdict(IReadOnlyList<DiagnosticFinding> findings)
    {
        var lines = new List<string> { "结论：" };
        foreach (var finding in findings)
        {
            var mark = finding.Severity switch
            {
                DiagnosticAnalyzer.High => "[需处理]",
                DiagnosticAnalyzer.Medium => "[注意]",
                _ => "[信息]"
            };
            lines.Add($"  {mark} {finding.Message}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>
    /// Renders the one-time note: a corrupt profile, a fresh install, or an install never proven to work.
    /// Re-run after a device refresh, so a first launch that found no touchpad still explains itself later.
    /// </summary>
    private void UpdateFirstRunNote()
    {
        if (FirstRunText is null || _firstRunNoteDone)
            return;

        // One line per decision: whether the note is visible was impossible to check from the outside.
        AppLog.Write($"first-run note: created={_settings.WasCreated} "
            + $"acknowledged={_settings.FirstRunAcknowledged} corrupt={SettingsStore.ProfileCorrupt} "
            + $"safe={SettingsStore.ForceSafeMode} device={(SelectedDevice is null ? "none" : "yes")}");

        if (SettingsStore.ProfileCorrupt)
        {
            FirstRunText.Text = "配置无法读取，已使用默认值；原文件备份为 settings.json.bak。"
                + "需要的话在「高级设置」里重新选一次设备。";
            FirstRunText.Visibility = Visibility.Visible;
            return;
        }

        if ((!_settings.WasCreated && _settings.FirstRunAcknowledged) || SettingsStore.ForceSafeMode)
            return;

        if (SelectedDevice is not { } device)
        {
            // Only say "nothing found" once an enumeration has actually run, otherwise every fresh install
            // briefly shows it before the device list is ready.
            if (!_devicesEnumerated)
                return;

            FirstRunText.Text = "还没发现 Precision Touchpad：确认触摸板在 Windows 设置里可用，"
                + "或到「诊断」页生成报告看是哪一步被拒。";
            FirstRunText.Visibility = Visibility.Visible;
            return;
        }

        var identity = device.Width.HasValue && device.Height.HasValue
            ? $"{device.Name} [{device.Vendor:X4}:{device.Product:X4}] · "
              + $"{device.Width.Value:F0}×{device.Height.Value:F0} mm"
            : $"{device.Name} [{device.Vendor:X4}:{device.Product:X4}]";

        // What "ready" means depends on the activation mode and on the whitelist's actual contents: claiming
        // "osu! is whitelisted" while the app is in blacklist or always-off mode was simply false.
        var mode = ActivationPolicy.Normalize(_settings.ActivationMode);
        var whitelistHasOsu = _settings.WhitelistApplications
            .Any(app => app.Contains("osu", StringComparison.OrdinalIgnoreCase));

        var modeNote = mode switch
        {
            ActivationPolicy.AlwaysOn => "当前是「始终运行」",
            ActivationPolicy.Whitelist when whitelistHasOsu => "白名单里已有 osu!",
            ActivationPolicy.Whitelist => "但白名单里还没有 osu!，在开始页添加后才会生效",
            ActivationPolicy.Blacklist => "当前是黑名单模式（除黑名单外都会生效）",
            ActivationPolicy.AlwaysOff => "当前是「始终关闭」，要在开始页切换模式才会生效",
            _ => ""
        };

        var driverMissing = _settings.OutputBackend == "tablet" && VirtualTabletBackend.ClientPath is null;
        FirstRunText.Text = driverMissing
            ? $"已经认出「{identity}」，但还差一步：先按上面的提示安装虚拟数位板驱动，再打开游戏。"
            : mode == ActivationPolicy.AlwaysOff
                ? $"已经认出「{identity}」。{modeNote}。"
                : $"已经准备好了：使用「{identity}」，{modeNote}，打开游戏就会生效。想改映射就在「手感」页调。";

        FirstRunText.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// The verdict as codes, for the log. A user who will not export a report can still send the log, and this
    /// line says which rules fired at the moment the session started or stopped.
    /// </summary>
    private string VerdictCodes()
    {
        var findings = DiagnosticAnalyzer.Analyze(BuildLiveFacts());

        // The device count is part of the line on purpose: a stop that happens before enumeration runs would
        // otherwise read as "no touchpad" and send someone hunting for the wrong problem.
        var codes = findings.Count == 0
            ? "none"
            : string.Join(",", findings.Select(finding => finding.Code));
        return $"devices={_devices.Count} {codes}";
    }

    private void HideFirstRunNote()
    {
        _firstRunNoteDone = true;
        if (FirstRunText is not null)
            FirstRunText.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Starts a 30 second observation window. The user is asked to draw on the pad; afterwards the window says
    /// whether frames arrived, whether any of them carried a contact, and therefore which side to look at.
    /// </summary>
    private void DiagnoseNoInput_Click(object sender, RoutedEventArgs e)
    {
        if (_diagnoseUntil is not null)
        {
            CompleteDiagnoseWindow("（提前结束）");
            return;
        }

        _diagnoseStartedSession = false;
        if (_receiver is null)
        {
            // Nothing is listening: a listen-only session is exactly what this needs.
            if (!_testListening)
            {
                _testListening = true;
                UpdateTouchTestButton();
                _deviceRemoved = false;
                _receiverStartFailed = false;
                _receiverRetryAfterUtc = DateTime.MinValue;
                StartBackgroundCapture();
                _diagnoseStartedSession = true;
            }
        }

        _diagnoseFrameBase = Interlocked.Read(ref _frameCount);
        _diagnoseEmptyBase = Interlocked.Read(ref _emptyFrames);
        Interlocked.Exchange(ref _diagEmptyFrames, 0);
        Interlocked.Exchange(ref _diagSingleFrames, 0);
        Interlocked.Exchange(ref _diagMultiFrames, 0);
        _diagnoseUntil = DateTimeOffset.UtcNow.AddSeconds(30);

        DiagnoseResultText.Text = _receiver is null
            ? "30 秒观察窗无法启动：采集没有起来（见上方提示）。"
            : "正在观察 30 秒：请用手指在触摸板上画几圈，别抬起。";
        DiagnoseResultText.Visibility = Visibility.Visible;
        AppLog.Write($"diagnose window started (30s), listening={_receiver is not null}");
    }

    /// <summary>Appends the last observation-window conclusion, if the user ran one this session.</summary>
    private List<DiagnosticFinding> WithDiagnoseFinding(IReadOnlyList<DiagnosticFinding> findings)
    {
        var combined = findings.ToList();
        if (_lastDiagnoseFinding is { } diagnose)
            combined.Add(diagnose);

        return combined;
    }

    /// <summary>
    /// The header used to show only what was wrong, so "everything is fine" had to be inferred from silence. This
    /// puts the same verdict the report carries into one word.
    /// </summary>
    private void UpdateHeaderStatus(string status)
    {
        if (HeaderStatusText is null)
            return;

        var (text, brushKey) = status switch
        {
            "problem" => ("● 有问题", "Accent"),
            "attention" => ("● 需注意", "PauseInk"),
            _ => ("● 正常", "StatusOkDot")
        };

        if (HeaderStatusText.Text == text)
            return;

        HeaderStatusText.Text = text;
        if (TryFindResource(brushKey) is System.Windows.Media.Brush brush)
            HeaderStatusText.Foreground = brush;
    }

    private void CompleteDiagnoseWindow(string prefix = "")
    {
        _diagnoseUntil = null;

        var frames = Interlocked.Read(ref _frameCount) - _diagnoseFrameBase;
        var empty = Interlocked.Read(ref _emptyFrames) - _diagnoseEmptyBase;
        var withContact = frames - empty;

        // "No frames" only means something if the user actually touched the pad; the button says they did, but
        // the window is 30 seconds and people click and then wait.
        var verdict = frames == 0
            ? "30 秒内没有收到任何帧。如果你刚才确实摸了触摸板，说明它没有在上报触点（不是游戏侧的问题）；"
              + "如果没摸，请再点一次，并在 30 秒内一直用手指在板上画圈。"
            : withContact == 0
                ? $"30 秒内收到 {frames} 帧（报告 {SelectedDevice?.ObservedReportLength?.ToString() ?? "?"} 字节），"
                  + "但没有任何一帧带着触点：设备在报，只是 Tip/Confidence 位与预期不符。"
                : $"30 秒内收到 {frames} 帧，其中 {withContact} 帧带触点：输入链路正常，问题应在游戏侧（后端 / 映射 / 过滤）。";

        var shape = $"empty={Interlocked.Read(ref _diagEmptyFrames)} "
            + $"single={Interlocked.Read(ref _diagSingleFrames)} "
            + $"multi={Interlocked.Read(ref _diagMultiFrames)}";
        var reportLength = SelectedDevice?.ObservedReportLength;

        DiagnoseResultText.Text = prefix + verdict;
        DiagnoseResultText.Visibility = Visibility.Visible;
        _diagnoseSummary = BuildDiagnoseSummary(verdict, frames, withContact, shape, reportLength);

        _lastDiagnoseAtUtc = DateTimeOffset.UtcNow;
        _lastDiagnoseStats = (frames, withContact, Interlocked.Read(ref _diagEmptyFrames),
            Interlocked.Read(ref _diagSingleFrames), Interlocked.Read(ref _diagMultiFrames), reportLength);
        // The useful next step for a window that found nothing is to share the numbers, not to rescan.
        _lastDiagnoseFinding = frames == 0
            ? new DiagnosticFinding(DiagnosticAnalyzer.High, "diagnose-no-frames", verdict,
                Actions.CopyDiagnoseSummary)
            : withContact == 0
                ? new DiagnosticFinding(DiagnosticAnalyzer.High, "diagnose-no-contact", verdict,
                    Actions.CopyDiagnoseSummary)
                : new DiagnosticFinding(DiagnosticAnalyzer.Info, "diagnose-link-ok", verdict);
        DiagnoseCopyButton.Visibility = Visibility.Visible;
        DiagnoseCopyButton.Content = "复制这段结论";
        AppLog.Write($"diagnose window result: frames={frames} framesWithContact={withContact} {shape} "
            + $"reportLength={reportLength?.ToString() ?? "n/a"}");

        if (_diagnoseStartedSession)
        {
            // Leave the machine as it was: stop the temporary listen-only session.
            _testListening = false;
            UpdateTouchTestButton();
            if (!_serviceActive)
                StopCapture();
            _diagnoseStartedSession = false;
        }
    }

    /// <summary>
    /// A few lines a user can paste into an issue without exporting anything: version, backend, mode, device,
    /// what the window measured, and the conclusion. No coordinates and no paths, like the rest of the app.
    /// </summary>
    private string BuildDiagnoseSummary(string verdict, long frames, long withContact, string shape, int? reportLength)
    {
        // Same identity the first page shows; the physical size lives in the descriptor string the app formats.
        var device = SelectedDevice is { } selected
            ? $"{selected.Name} [{selected.Vendor:X4}:{selected.Product:X4}]"
            : "no device selected";

        return string.Join(Environment.NewLine, new[]
        {
            $"Touchpad2Tablet {typeof(App).Assembly.GetName().Version?.ToString() ?? "0.1.0"}",
            $"backend={_settings.OutputBackend} mode={_settings.ActivationMode} suspended={_sessionSuspended}",
            $"device={device}",
            $"30s window: frames={frames} framesWithContact={withContact} {shape} reportLength={reportLength?.ToString() ?? "n/a"}",
            $"verdict={verdict}"
        });
    }

    private void DiagnoseCopy_Click(object sender, RoutedEventArgs e) => CopyDiagnoseSummary();

    /// <summary>Puts the observation-window summary on the clipboard, from either entry point.</summary>
    private void CopyDiagnoseSummary()
    {
        if (_diagnoseSummary is null)
            return;

        try
        {
            System.Windows.Clipboard.SetText(_diagnoseSummary);
            if (DiagnoseCopyButton is not null)
                DiagnoseCopyButton.Content = "已复制";

            AppLog.Write("diagnose window summary copied to the clipboard");
        }
        catch (Exception ex)
        {
            // The clipboard can be locked by another process; say so instead of pretending it worked.
            if (DiagnoseCopyButton is not null)
                DiagnoseCopyButton.Content = "复制失败，请稍后再试";

            AppLog.Write("diagnose window summary copy failed: " + ex.Message);
        }
    }

    private void Receiver_Error(Exception exception)    {
        _lastInputError = $"{exception.GetType().Name}: {exception.Message}";
        AppLog.Write($"input reading failed: {_lastInputError}");
        Dispatcher.BeginInvoke(new Action(() => FooterStatus.Text = "输入读取异常：" + exception.Message));
    }

    private void Receiver_Removed()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            // Keep the watchdog from re-opening the same dead handle: only a device refresh clears
            // this, and that is exactly what the hint below asks for.
            _deviceRemoved = true;
            AppLog.Write("touchpad removed: capture stopped, waiting for the device to reappear");
            StopCapture();
            _receiverStartFailed = true;
            InputPreviewText.Text = "触摸板已断开，请刷新设备列表。";
            FooterStatus.Text = "输入设备已断开，后台监听已暂停。";
            UpdateActivationStatus();
        }));
    }

    private void StopCapture()
    {
        // _tabletStartInFlight is deliberately left alone: an attach may still be running on the pool, and
        // clearing the flag here is what let a second Start() race it over the fixed USB/IP port. The async
        // completion always clears it.
        _tabletHasPosition = false;
        Interlocked.Increment(ref _sessionGeneration);
        var receiver = _receiver;
        var wasCapturing = receiver is not null;
        _receiver = null;

        // Nothing below needs a periodic snapshot once the session is gone; without this the timer kept firing
        // the live-hint analysis every two seconds for the rest of the process.
        _statsTimer.Stop();

        if (wasCapturing && _deactivationRequestedAtUtc is { } released)
        {
            _deactivationLatencyMs = (DateTimeOffset.UtcNow - released).TotalMilliseconds;
            _deactivationRequestedAtUtc = null;
            AppLog.Write($"deactivation latency: {_deactivationLatencyMs:F0} ms (focus lost to pen released)");
        }

        // Order matters twice over: mark the session as stopping so an in-flight frame keeps quiet, then
        // stop the producer before its sinks are disposed, and only then filter/release.
        _captureStopping = true;

        AppLog.Write("verdict at capture stop: " + VerdictCodes());

        var sessionSummary = $"capture stop: frames={Interlocked.Read(ref _frameCount)} "
            + $"single={Interlocked.Read(ref _singleFrames)} multi={Interlocked.Read(ref _multiFrames)} "
            + $"penWrites={Interlocked.Read(ref _penWrites)} "
            + $"gateSuppressed={GateCount(_mouseGate?.SuppressedCount)} gatePassed={GateCount(_mouseGate?.PassedCount)} gatePromoted={GateCount(_mouseGate?.PromotedCount)} gateAwayFromPen={GateCount(_mouseGate?.SuppressedAwayFromPen)} gatePromotedButtons={GateCount(_mouseGate?.SuppressedPromotedButton)} gateAtPen={GateCount(_mouseGate?.PassedAtPenCount)}";
        // A stop ends the session: leaving the start marker (or the last published point) in place made a
        // finished session read as live.
        _captureStartedAtUtc = null;
        _captureStartedCpuMs = null;
        TouchpadControl.Enabled = true;
        Volatile.Write(ref _lastPublished, null);
        Interlocked.Increment(ref _publishedSessionId);

        var stoppedCleanly = true;
        try
        {
            receiver?.Dispose();
            stoppedCleanly = receiver?.DisposedCleanly ?? true;
            _lastStopWasClean = stoppedCleanly;
        }
        catch (Exception ex)
        {
            AppLog.Write("receiver dispose failed: " + ex.Message);
        }
        receiver = null;

        DisposeMouseGate();
        try { _tablet?.Release(); } catch { }
        try { _tablet?.Stop(); } catch { }
        try { _tablet?.Dispose(); } catch { }
        _tablet = null;
        // A reader that refused to stop may still be inside a synchronous HID write while holding the
        // output's lock. Releasing it here would then block the UI thread for ever, so hand it to the pool.
        var output = _vmultiOutput;
        _vmultiOutput = null;
        if (stoppedCleanly)
        {
            try { output?.Release(); } catch { }
            try { output?.Dispose(); } catch { }
        }
        else
        {
            AppLog.Write("capture stop: reader did not stop in time, releasing the pen output off-thread");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { output?.Release(); } catch { }
                try { output?.Dispose(); } catch { }
            });
        }
        TouchpadControl.Reset();

        if (receiver is not null)
        {
            try { receiver.Dispose(); }
            catch { }
        }

        ClearTouchDots();
        if (wasCapturing)
            AppLog.Write(sessionSummary);
        if (wasCapturing && InputPreviewText is not null)
            InputPreviewText.Text = "后台输入监听已停止。";
        if (ServiceStatusText is not null && !_serviceActive)
            ServiceStatusText.Text = "后台驻留正常，触摸板输入监听已暂停。";

        // The card describes the mounted device, so it must follow the capture state; before this it
        // only refreshed at startup and on the manual refresh button.
        if (wasCapturing)
            RefreshVMultiStatus();
    }

    private void RefreshVMulti_Click(object sender, RoutedEventArgs e)
    {
        _vmultiReconnectRequired = false;
        RefreshVMultiStatus();

        if (_serviceActive)
        {
            StopCapture();
            _receiverStartFailed = false;
            StartBackgroundCapture();
        }

        UpdateActivationStatus();
    }

    private async void InstallVMulti_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var status = VMultiDriverManager.GetStatus();
            var allowServiceConflict = false;

            if (status.HasServiceConflict)
            {
                var answer = System.Windows.MessageBox.Show(
                    this,
                    status.Detail + Environment.NewLine + Environment.NewLine
                    + "继续安装可能替换现有 vmulti.sys，并影响该厂商的数位板或其他输入设备。"
                    + Environment.NewLine + "只有在你确认可以承担此影响时才继续。",
                    "VMulti 驱动冲突确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (answer != MessageBoxResult.Yes)
                    return;

                allowServiceConflict = true;
            }

            InstallVMultiButton.IsEnabled = false;
            RefreshVMultiButton.IsEnabled = false;
            VMultiStatusText.Text = "正在准备 VMulti 驱动…";
            VMultiDetailText.Text = "正在下载官方驱动包、校验 SHA-256 和 Microsoft 驱动目录签名。";
            FooterStatus.Text = "正在准备 VMulti 驱动安装。";

            try
            {
                var result = await VMultiDriverManager.DownloadAndInstallAsync(allowServiceConflict);
                _vmultiReconnectRequired = false;
                VMultiStatusText.Text = result.IsReady ? "兼容 VMulti 已就绪" : "驱动已安装，等待 Windows 重新枚举";
                VMultiDetailText.Text = result.Message;

                if (result.RequiresReboot)
                {
                    System.Windows.MessageBox.Show(this, result.Message, "VMulti 驱动安装", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else if (_serviceActive)
                {
                    StopCapture();
                    _receiverStartFailed = false;
                    StartBackgroundCapture();
                }

                FooterStatus.Text = result.Message;
            }
            catch (OperationCanceledException ex)
            {
                VMultiStatusText.Text = "已取消驱动安装";
                VMultiDetailText.Text = ex.Message;
                FooterStatus.Text = ex.Message;
            }
            catch (Exception ex)
            {
                VMultiStatusText.Text = "VMulti 驱动安装失败";
                VMultiDetailText.Text = ex.Message;
                FooterStatus.Text = "VMulti 驱动安装失败：" + ex.Message;
            }
            finally
            {
                RefreshVMultiStatus();
                InstallVMultiButton.IsEnabled = !VMultiDriverManager.GetStatus().IsInstalled;
                RefreshVMultiButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            // async void means there is no caller to observe the fault: an unhandled exception here would
            // take the whole process down mid-install. Report it instead.
            AppLog.Write("InstallVMulti_Click failed: " + ex);
            FooterStatus.Text = $"安装出错：{ex.GetType().Name}: {ex.Message}";
        }
    }

    private bool _vmultiStatusInFlight;

    /// <summary>
    /// Refreshes the driver card. The probe enumerates HID devices, so it runs on the thread pool and the
    /// result is applied back on the UI thread; doing it inline froze the window whenever a game was
    /// entered or left.
    /// </summary>
    private void RefreshVMultiStatus()
    {
        if (_vmultiStatusInFlight)
            return;

        _vmultiStatusInFlight = true;
        _ = Task.Run(() =>
        {
            VMultiDriverStatus status;
            try
            {
                status = VMultiDriverManager.GetStatus();
            }
            catch
            {
                _vmultiStatusInFlight = false;
                return;
            }

            Dispatcher.BeginInvoke(new Action(() =>
            {
                _vmultiStatusInFlight = false;
                ApplyVMultiStatus(status);
            }));
        });
    }

    private void ApplyVMultiStatus(VMultiDriverStatus status)
    {

        // When the virtual tablet owns the pen, this card must describe that device instead of
        // claiming a live VMulti channel: the two backends are mutually exclusive and users read
        // this panel to know what is actually mounted.
        if (_tablet is { IsRunning: true } tablet)
        {
            VMultiStatusText.Text = "虚拟数位板已挂载";
            VMultiDetailText.Text = tablet.Detail + " VMulti 作为备用后端保留，切回后此处会显示它的状态。";
            InstallVMultiButton.IsEnabled = false;
            return;
        }

        if (_vmultiOutput is not null)
        {
            VMultiStatusText.Text = "兼容 VMulti 已连接";
            VMultiDetailText.Text = "虚拟笔控制通道已打开。触摸板单指接触会发送绝对坐标笔输入；当前不模拟真实压感。";
            InstallVMultiButton.IsEnabled = false;
            return;
        }

        if (_vmultiReconnectRequired)
        {
            VMultiStatusText.Text = "虚拟笔输出需要重新连接";
            VMultiDetailText.Text = "上一次输出发生错误。请检查驱动后点击“刷新并重连”。";
        }
        else
        {
            VMultiStatusText.Text = status.Title;
            VMultiDetailText.Text = status.Detail;
        }

        InstallVMultiButton.IsEnabled = !status.IsInstalled;
    }

    private void GenerateReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.GetCurrentProcess();
            var runtime = new DiagnosticRuntime(
                Capturing: _receiver is not null,
                OutputBackend: _settings.OutputBackend,
                VirtualTabletState: _tablet is { IsRunning: true } ? "running" : "not mounted",
                SelectedDeviceName: SelectedDevice?.Name ?? "none",
                DeviceCount: _devices.Count,
                Frames: Interlocked.Read(ref _frameCount),
                SingleFrames: Interlocked.Read(ref _singleFrames),
                MultiFrames: Interlocked.Read(ref _multiFrames),
                PenWrites: Interlocked.Read(ref _penWrites),
                GateSuppressed: _mouseGate?.SuppressedCount ?? -1,
                GatePassed: _mouseGate?.PassedCount ?? -1,
                GatePromoted: _mouseGate?.PromotedCount ?? -1,
                GateState: _mouseGate is null ? "not installed" : "installed",
                LastInputError: _lastInputError,
                CaptureStartedAtUtc: _captureStartedAtUtc,
                ReceiverStartupError: _lastReceiverError,
                // "capturing" alone cannot tell "not activated" from "start failed" from "paused by the user",
                // and those are the three usual answers to "it does nothing".
                ServiceActive: _serviceActive,
                TestListening: _testListening,
                EmergencyPaused: !TouchpadControl.Enabled,
                ReceiverAlive: _receiver is not null,
                Published: Volatile.Read(ref _lastPublished),
                SessionGeneration: Volatile.Read(ref _publishedSessionId),
                EffectiveBackend: EffectiveBackend,
                GateAvailable: _mouseGate is not null,
                GateAwayFromPen: _mouseGate?.SuppressedAwayFromPen ?? -1,
                GatePromotedButtons: _mouseGate?.SuppressedPromotedButton ?? -1,
                GateAtPen: _mouseGate?.PassedAtPenCount ?? -1,
                ActivationLatencyMs: _activationLatencyMs,
                DeactivationLatencyMs: _deactivationLatencyMs,
                ProcessCpuMs: process.TotalProcessorTime.TotalMilliseconds,
                SessionCpuMs: _captureStartedCpuMs is { } sessionStart
                    ? Math.Max(0, process.TotalProcessorTime.TotalMilliseconds - sessionStart)
                    : -1,
                ThreadCount: process.Threads.Count,
                HandleCount: process.HandleCount,
                WorkingSetMb: Math.Round(process.WorkingSet64 / 1048576d, 1),
                PrivateMb: Math.Round(process.PrivateMemorySize64 / 1048576d, 1));

            var verdict = WithDiagnoseFinding(DiagnosticAnalyzer.Analyze(BuildLiveFacts(
                sampleStale: runtime.Published is { } sample && sample.SessionGeneration != runtime.SessionGeneration)));

            var diagnose = _lastDiagnoseAtUtc is { } diagnoseAt && _lastDiagnoseFinding is { } diagnoseFinding
                ? new DiagnosticDiagnoseSample(diagnoseAt, diagnoseFinding.Severity, diagnoseFinding.Code,
                    diagnoseFinding.Message, _lastDiagnoseStats.Frames, _lastDiagnoseStats.WithContact,
                    _lastDiagnoseStats.Empty, _lastDiagnoseStats.Single, _lastDiagnoseStats.Multi,
                    _lastDiagnoseStats.ReportLength)
                : null;

            var generated = DiagnosticReportService.Generate(_settings, _devices, runtime,
                _receiver?.FirstRawReport, _receiver?.FirstContactReport, verdict, diagnose);
            _reportJson = generated.Json;
            _reportPath = generated.FilePath;
            ReportPreview.Text = FormatVerdict(verdict) + "\n\n" + _reportJson;
            FooterStatus.Text = "诊断报告已生成并保存在本地：" + _reportPath;
        }
        catch (Exception ex)
        {
            FooterStatus.Text = "生成诊断报告失败：" + ex.Message;
        }
    }

    private void CopyReport_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_reportJson))
            GenerateReport_Click(sender, e);

        if (!string.IsNullOrWhiteSpace(_reportJson))
        {
            try
            {
                System.Windows.Clipboard.SetText(_reportJson);
                FooterStatus.Text = "诊断报告已复制到剪贴板。";
            }
            catch (Exception ex)
            {
                // Another process can hold the clipboard open; that must not take the app down.
                FooterStatus.Text = "剪贴板被占用，复制失败：" + ex.Message;
            }
        }
    }

    private void SubmitReport_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_reportJson))
            GenerateReport_Click(sender, e);

        try
        {
            var url = ReportSubmissionService.BuildIssueUrl(_devices);
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            FooterStatus.Text = "已打开 GitHub 报告页面。请检查内容，并手动附加本地 JSON 报告后提交。";
        }
        catch (Exception ex)
        {
            FooterStatus.Text = "无法打开 GitHub 报告页面：" + ex.Message;
        }
    }

    private void OpenReportFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = _reportPath is not null
            ? Path.GetDirectoryName(_reportPath)
            : Path.Combine(SettingsStore.DirectoryPath, "Reports");

        Directory.CreateDirectory(folder!);
        Process.Start(new ProcessStartInfo(folder!) { UseShellExecute = true });
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        _allowExit = true;
        Close();
    }

    /// <summary>
    /// A plugged, unplugged or rearranged display invalidates the cached monitor list and the picker,
    /// otherwise the output range still offers a monitor that is gone and cannot offer the new one.
    /// </summary>
    /// <summary>
    /// Manual update check. Only ever runs when the user asks for it: no startup polling, no telemetry.
    /// </summary>
    private async Task CheckForUpdatesAsync(bool trayInitiated)
    {
        if (_updateCheckRunning)
            return;

        _updateCheckRunning = true;
        try
        {
            if (!trayInitiated && CheckUpdatesButton is not null)
            {
                CheckUpdatesButton.IsEnabled = false;
                CheckUpdatesButton.Content = "正在检查…";
            }

            FooterStatus.Text = "正在检查更新…";
            var result = await UpdateChecker.CheckAsync(CancellationToken.None);

            if (result.Error is not null)
            {
                FooterStatus.Text = "检查更新失败：" + result.Error;
                AppLog.Write("update check failed: " + result.Error);
                if (trayInitiated)
                    ShowTrayMessage("检查更新失败", result.Error);

                return;
            }

            if (!result.HasNewer)
            {
                FooterStatus.Text = $"已是最新版本（{UpdateChecker.CurrentVersionString}）。";
                if (trayInitiated)
                    ShowTrayMessage("已是最新版本", $"当前 {UpdateChecker.CurrentVersionString}。");

                return;
            }

            FooterStatus.Text = $"发现新版本 {result.Tag}（当前 {UpdateChecker.CurrentVersionString}）。";
            AppLog.Write($"update available: {result.Tag} (running {UpdateChecker.CurrentVersionString})");

            var answer = System.Windows.MessageBox.Show(
                $"发现新版本 {result.Tag}（当前 {UpdateChecker.CurrentVersionString}）。要打开下载页吗？",
                "检查更新",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (answer == MessageBoxResult.Yes && result.Url is { Length: > 0 } url)
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            FooterStatus.Text = "检查更新失败：" + ex.Message;
            AppLog.Write("update check threw: " + ex);
        }
        finally
        {
            _updateCheckRunning = false;
            if (CheckUpdatesButton is not null)
            {
                CheckUpdatesButton.IsEnabled = true;
                CheckUpdatesButton.Content = "检查更新";
            }
        }
    }

    private void CheckUpdates_Click(object sender, RoutedEventArgs e) => _ = CheckForUpdatesAsync(trayInitiated: false);

    /// <summary>
    /// Shows the "one more step" card only while the virtual tablet is selected and its driver is missing,
    /// so a fresh machine is never left silently producing nothing.
    /// </summary>
    private void UpdateDriverPrompt()
    {
        if (DriverPromptBox is null)
            return;

        var wantsTablet = string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase);
        var missing = VirtualTabletBackend.ClientPath is null;
        DriverPromptBox.Visibility = wantsTablet && missing ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Runs the shipped driver installer with elevation. The app itself never installs a kernel driver; it
    /// only starts the script that does, and reports what happened.
    /// </summary>
    private async void InstallDriver_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var script = Path.Combine(AppContext.BaseDirectory, "tools", "install-virtual-tablet.ps1");
            if (!File.Exists(script))
            {
                FooterStatus.Text = @"找不到驱动安装脚本（tools\install-virtual-tablet.ps1），请重新解压发布包。";
                return;
            }

            InstallDriverButton.IsEnabled = false;
            InstallDriverButton.Content = "正在安装…";
            try
            {
                // RunAs is what makes Windows show the UAC prompt: driver installation always needs an
                // administrator, and the app itself must not be running elevated.
                var startInfo = new ProcessStartInfo("powershell.exe",
                    $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"")
                {
                    UseShellExecute = true,
                    Verb = "runas"
                };

                AppLog.Write("driver install started: " + script);
                using var process = Process.Start(startInfo);
                if (process is not null)
                    await Task.Run(() => process.WaitForExit(240_000));

                var installed = VirtualTabletBackend.ClientPath is not null;
                FooterStatus.Text = installed
                    ? "驱动已安装。重新插拔一次游戏窗口（或重启软件）后虚拟数位板就能挂载。"
                    : "驱动安装未完成，可以重试，或先用 VMulti 后端。";
                AppLog.Write(installed
                    ? "driver install finished: usbip client found"
                    : "driver install finished but the usbip client is still missing");

                UpdateDriverPrompt();
                UpdateChecklist(force: true);
                UpdateActivationStatus();
            }
            catch (Exception ex)
            {
                // 1223 is the user pressing "No" on the UAC prompt: not an error worth shouting about.
                FooterStatus.Text = ex.HResult == 1223
                    ? "已取消安装（需要管理员授权才能装驱动）。"
                    : "安装驱动失败：" + ex.Message;
                AppLog.Write("driver install failed: " + ex);
            }
            finally
            {
                InstallDriverButton.IsEnabled = true;
                InstallDriverButton.Content = "安装驱动";
            }
        }
        catch (Exception ex)
        {
            // async void means there is no caller to observe the fault: an unhandled exception here would
            // take the whole process down mid-install. Report it instead.
            AppLog.Write("InstallDriver_Click failed: " + ex);
            FooterStatus.Text = $"安装出错：{ex.GetType().Name}: {ex.Message}";
        }
    }

    private void SwitchToVMulti_Click(object sender, RoutedEventArgs e)
    {
        _settings.OutputBackend = "vmulti";
        SaveSettings();
        BackendCombo.SelectedValue = "vmulti";
        UpdateDriverPrompt();
        UpdateChecklist(force: true);
        FooterStatus.Text = "已改用 VMulti 后端（无需驱动，但 lazer 的 Tablet 设置不可用）。";

        if (_serviceActive)
        {
            StopCapture();
            StartBackgroundCapture();
        }
    }

    /// <summary>Chinese name of an activation mode, for sentences that would otherwise show the raw enum.</summary>
    private static string ActivationModeLabel(string? mode) => ActivationPolicy.Normalize(mode) switch
    {
        ActivationPolicy.AlwaysOn => "总是开启",
        ActivationPolicy.Whitelist => "白名单",
        ActivationPolicy.Blacklist => "黑名单",
        ActivationPolicy.AlwaysOff => "总是关闭",
        _ => "未知模式"
    };

    /// <summary>
    /// Applies the profile an osu! player wants, in one click: only inside the game, whole touchpad mapped,
    /// no rotation or inversion, the touchpad's own relative movement filtered, and the virtual tablet
    /// backend when its driver is installed. Everything it touches is reported in the status line.
    /// </summary>
    private void QuickSetup_Click(object sender, RoutedEventArgs e)
    {
        var changes = new List<string>();

        if (!ActivationPolicy.Normalize(_settings.ActivationMode).Equals(ActivationPolicy.Whitelist))
        {
            _settings.ActivationMode = ActivationPolicy.Whitelist;
            changes.Add("只在白名单程序里生效");
        }

        foreach (var entry in new[] { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe" })
        {
            if (!_settings.WhitelistApplications.Any(existing =>
                    string.Equals(existing, entry, StringComparison.OrdinalIgnoreCase)))
            {
                _settings.WhitelistApplications.Add(entry);
                changes.Add($"白名单加入 {entry}");
            }
        }

        var backend = VirtualTabletBackend.ClientPath is not null ? "tablet" : "vmulti";
        if (!string.Equals(_settings.OutputBackend, backend, StringComparison.OrdinalIgnoreCase))
        {
            _settings.OutputBackend = backend;
            changes.Add($"输出后端切到{(backend == "tablet" ? "虚拟数位板" : "VMulti")}");
        }

        if (_settings.AreaLeft != 0 || _settings.AreaTop != 0 || _settings.AreaWidth < 100 || _settings.AreaHeight < 100)
        {
            _settings.AreaLeft = 0;
            _settings.AreaTop = 0;
            _settings.AreaWidth = 100;
            _settings.AreaHeight = 100;
            changes.Add("映射区域恢复为整块触摸板");
        }

        if (_settings.RotationDegrees != 0 || _settings.InvertX || _settings.InvertY)
        {
            _settings.RotationDegrees = 0;
            _settings.InvertX = false;
            _settings.InvertY = false;
            changes.Add("清除旋转与反转");
        }

        if (!_settings.SuppressNativeMouseMove)
        {
            _settings.SuppressNativeMouseMove = true;
            changes.Add("过滤触摸板自身的相对移动");
        }

        // Re-enter the running session so the new backend/area take effect immediately.
        SyncQuickSetupControls();
        SaveSettings();

        if (_serviceActive)
        {
            StopCapture();
            StartBackgroundCapture();
        }

        FooterStatus.Text = changes.Count == 0
            ? "已经就是推荐配置，无需改动。"
            : "已按 osu! 玩法配置好：" + string.Join("；", changes) + "。";

        AppLog.Write("quick setup: " + (changes.Count == 0 ? "already configured" : string.Join("; ", changes)));
        UpdateChecklist(force: true);
        UpdateAreaPreview();
    }

    /// <summary>Pushes the quick-setup result into the controls that show it.</summary>
    private void SyncQuickSetupControls()
    {
        _loading = true;
        try
        {
            ModeWhitelist.IsChecked = true;
            BackendCombo.SelectedValue = string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
                ? "tablet"
                : "vmulti";
            SuppressNativeCheckBox.IsChecked = _settings.SuppressNativeMouseMove;
            InvertXCheckBox.IsChecked = _settings.InvertX;
            InvertYCheckBox.IsChecked = _settings.InvertY;
            RotationSlider.Value = _settings.RotationDegrees;
            SyncAreaSlidersFromSettings();
        }
        finally
        {
            _loading = false;
        }

        WhitelistListBox.ItemsSource = null;
        WhitelistListBox.ItemsSource = _settings.WhitelistApplications;
        UpdateActivationStatus();
    }

    private void ShowTrayMessage(string title, string text)
    {
        try
        {
            _tray?.ShowBalloonTip(4000, title, text, Forms.ToolTipIcon.Info);
        }
        catch
        {
            // A balloon that cannot be shown is not worth surfacing.
        }
    }

    /// <summary>
    /// True when the app should draw its preview at all. While another application is in the foreground the
    /// window sits behind it, nobody can see the dots, and WPF would still redraw them up to 60 times a second
    /// on the GPU the game is using.
    /// </summary>
    private bool PreviewWanted => IsVisible && !IsMinimized && (_foregroundIsSelf || !_serviceActive);

    private void RefreshPreviewWanted()
    {
        var wanted = PreviewWanted;
        if (wanted == _previewVisible)
            return;

        _previewVisible = wanted;
        // One line per transition, so a log can show the preview really idles while a game has focus.
        AppLog.Write($"preview rendering: {(wanted ? "on" : "off")} "
            + $"(foreground={(_foregroundIsSelf ? "app" : "other")}, visible={IsVisible}, minimised={IsMinimized}, "
            + $"capture={(_serviceActive ? "active" : "idle")})");
    }

    private void Window_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _previewVisible = PreviewWanted;

        // Coming back from the tray: render whatever the last frame was, otherwise the picture keeps
        // showing the state from before the window was hidden until the finger moves again.
        if (_previewVisible)
            RepostPreview();
    }

    /// <summary>
    /// Schedules one extra render shortly after a throttled frame. Called from the receiver thread, where a
    /// DispatcherTimer would be bound to a thread that has no dispatcher loop and therefore never tick - the
    /// flag then stayed set and the preview never refreshed again.
    /// </summary>
    private void ScheduleTrailingPreview()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_previewTrailingTimer is null)
            {
                _previewTrailingTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
                _previewTrailingTimer.Tick += (_, _) =>
                {
                    _previewTrailingTimer!.Stop();
                    _previewTrailingScheduled = false;
                    RepostPreview();
                };
            }

            if (_previewTrailingScheduled)
                return;

            _previewTrailingScheduled = true;
            _previewTrailingTimer!.Start();
        }));
    }

    /// <summary>Renders the pending frame once, e.g. after the window becomes visible again.</summary>
    private void RepostPreview()
    {
        if (_previewPostPending || _pendingPreview is null)
            return;

        _previewPostPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _previewPostPending = false;
            var latest = _pendingPreview;
            if (_receiver is null || latest is null || !IsVisible || IsMinimized)
                return;

            UpdateAreaPreviewDot(latest.Points, latest.Contacts);
            if (DeviceTestTab.IsSelected)
                UpdateTouchPreview(latest.Points, latest.Contacts);
        }));
    }

    private bool IsMinimized => WindowState == WindowState.Minimized;

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        _previewVisible = PreviewWanted;
        if (_previewVisible)
            RepostPreview();
    }

    private void MainWindow_DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            PointerInterop.InvalidateVirtualScreenCache();
            _monitorLists = null;
            RefreshMonitorChoices();
            UpdateChecklist(force: true);
            UpdateAreaPreview();
            AppLog.Write("displays changed: monitor list refreshed");
        }));
    }

    private void MainWindow_SessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        // SystemEvents raises these on a worker thread; every path below touches the window.
        var reason = e.Reason;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            switch (reason)
            {
                case SessionSwitchReason.SessionLock:
                case SessionSwitchReason.RemoteDisconnect:
                case SessionSwitchReason.ConsoleDisconnect:
                    SuspendForSession(reason.ToString());
                    break;

                case SessionSwitchReason.SessionUnlock:
                case SessionSwitchReason.RemoteConnect:
                case SessionSwitchReason.ConsoleConnect:
                    ResumeFromSession(reason.ToString());
                    break;
            }
        }));
    }

    private void MainWindow_PowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        var mode = e.Mode;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (mode == PowerModes.Suspend)
                SuspendForSession("Suspend");
            else if (mode == PowerModes.Resume)
                ResumeFromSession("Resume");
        }));
    }

    /// <summary>Stops input and releases the pen while the session is not visible to the user.</summary>
    private void SuspendForSession(string reason)
    {
        if (_sessionSuspended)
            return;

        _sessionSuspended = true;
        AppLog.Write("session suspended (" + reason + "): stopping capture and releasing the pen");
        try
        {
            StopCapture();
            EvaluateActivationState();
            UpdateActivationStatus();
        }
        catch (Exception ex)
        {
            // Defence in depth: even if something calls this from a foreign thread, losing one suspension is
            // better than taking the process down while the user is away from the keyboard.
            AppLog.Write("session suspend failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private void ResumeFromSession(string reason)
    {
        if (!_sessionSuspended)
            return;

        _sessionSuspended = false;
        AppLog.Write("session resumed (" + reason + "): re-evaluating activation");
        EvaluateActivationState();
        UpdateActivationStatus();
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // A settings write may still be waiting on the debounce timer, or may have failed and be retried;
        // flush it so a quick exit keeps the last change.
        if (_saveDebounce?.IsEnabled == true || _settingsDirty)
            SaveSettingsNow();

        // The detach runs on the thread pool; the process is about to disappear, so give it a moment or the
        // virtual device stays mounted as a ghost until the next reboot.
        if (_allowExit && !VirtualTabletBackend.WaitForShutdown(TimeSpan.FromSeconds(3)))
            AppLog.Write("exit: the queued USB/IP detach did not finish in time");

        if (!_allowExit)
        {
            e.Cancel = true;
            Hide();
            FooterStatus.Text = "程序仍在系统托盘运行。可从托盘菜单切换模式或完全退出。";
            return;
        }

        SystemEvents.SessionSwitch -= MainWindow_SessionSwitch;
        SystemEvents.PowerModeChanged -= MainWindow_PowerModeChanged;

        _statsTimer.Stop();
        _activationTimer.Stop();
        _foregroundMonitor?.Dispose();
        _foregroundMonitor = null;
        StopCapture();
        foreach (var device in _devices)
            device.Dispose();
        _devices.Clear();

        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }
    }
}

internal sealed class AppSettings
{
    /// <summary>Bumped whenever a stored value has to be reinterpreted; see <see cref="SettingsStore.Load"/>.</summary>
    public const int CurrentSchema = 1;

    /// <summary>True when this launch runs with --safe, so dangerous settings were ignored.</summary>
    [JsonIgnore]
    public bool SafeMode { get; set; }

    /// <summary>True when a sliver mapping area was replaced with the full area at load time.</summary>
    [JsonIgnore]
    public bool AreaRecovered { get; set; }

    /// <summary>True when this launch had no stored profile and created the defaults.</summary>
    [JsonIgnore]
    public bool WasCreated { get; set; }

    /// <summary>
    /// Set once the first-run note has been shown for a working setup. Kept in the profile because the profile
    /// is written right after startup, so "the file exists" cannot distinguish a first launch from a second
    /// one - and an install that never worked must keep being told what to do.
    /// </summary>
    public bool FirstRunAcknowledged { get; set; }

    public int SchemaVersion { get; set; }
    public string SelectedDevicePath { get; set; } = "";
    public string SelectedDeviceSignature { get; set; } = "";
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public string ActivationMode { get; set; } = ActivationPolicy.Whitelist;
    public List<string> WhitelistApplications { get; set; } = new() { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe" };
    public List<string> BlacklistApplications { get; set; } = new();
    public double AreaLeft { get; set; }
    public double AreaTop { get; set; }
    public double AreaWidth { get; set; } = 100;
    public double AreaHeight { get; set; } = 100;
    public bool InvertX { get; set; }
    public bool InvertY { get; set; }
    /// <summary>
    /// True = a single finger presses the pen tip; false = move-only (keyboard-tap play style).
    /// A precision touchpad has no hover, so pressing the tip for every contact turns every cursor
    /// movement into a held-button drag; move-only is therefore the default.
    /// </summary>
    public bool TipDownOnContact { get; set; }
    /// <summary>Digital pressure sent while the tip is down. The touchpad has no real pressure source.</summary>
    public int PenPressure { get; set; } = 2048;
    /// <summary>Filters the touchpad's own relative mouse movement while the virtual pen is active.</summary>
    public bool SuppressNativeMouseMove { get; set; } = true;
    /// <summary>Rotates the mapped area about its centre, in degrees.</summary>
    public double RotationDegrees { get; set; }
    /// <summary>"vmulti" (default) or "tablet" for the virtual HID tablet backend.</summary>
    /// <summary>
    /// Default output backend. The virtual tablet is the product's point: it is the only backend that makes
    /// lazer's Tablet settings (area, rotation, pressure threshold) actually work. When the driver is not
    /// installed yet the app says so and offers to install it instead of silently doing nothing.
    /// </summary>
    public string OutputBackend { get; set; } = "tablet";

    /// <summary>Where the pen is mapped: "all" (the whole desktop), "primary" or "index".</summary>
    public string OutputMonitorMode { get; set; } = "all";

    /// <summary>Zero-based display index used when <see cref="OutputMonitorMode"/> is "index".</summary>
    public int OutputMonitorIndex { get; set; }
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    /// <summary>
    /// Set by <c>--safe</c> before the window loads. In this mode nothing that can make the pointer
    /// unusable is honoured: the full area is mapped, clicks are move-only, only the whitelist can arm
    /// the app and the pen goes to the VMulti backend. Nothing is written back, so the stored profile
    /// survives untouched.
    /// </summary>
    public static bool ForceSafeMode { get; set; }

    /// <summary>True when the stored profile could not be read and defaults were used instead.</summary>
    public static bool ProfileCorrupt { get; private set; }

    /// <summary>
    /// Set by <c>--trace-reports</c>. Logs the tablet reports actually sent (throttled to 20 per second), so a
    /// report from a user's machine shows exactly what the game was told when a movement looked wrong.
    /// </summary>
    public static bool TraceReports { get; set; }

    public static string DirectoryPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Touchpad2Tablet");

    internal static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static AppSettings Load()
    {
        AppSettings settings;
        var storedProfileExisted = File.Exists(FilePath);
        try
        {
            settings = storedProfileExisted
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex)
        {
            // A corrupt profile must not look like a fresh install (that would also change first-run
            // behaviour): say what happened and start from defaults.
            AppLog.Write("settings could not be read, using defaults: " + ex);
            ProfileCorrupt = true;
            return new AppSettings { SchemaVersion = AppSettings.CurrentSchema, WasCreated = true };
        }

        if (!storedProfileExisted)
        {
            // A fresh profile already has the current defaults; recording a migration for it would
            // only add noise to the log and write the file before the user changed anything.
            settings.SchemaVersion = AppSettings.CurrentSchema;
            settings.WasCreated = true;

            // Out of the box the virtual tablet is the intended backend. If its driver is missing the app
            // keeps the choice (so the UI can offer to install it) but says so loudly in the log.
            settings.OutputBackend = "tablet";
            AppLog.Write(VirtualTabletBackend.ClientPath is not null
                ? "first run: starting on the virtual tablet backend"
                : "first run: virtual tablet selected but the USB/IP driver is missing; "
                  + "the setup page offers to install it");

            return settings;
        }

        if (ForceSafeMode)
        {
            var saved = $"{settings.AreaLeft:F0},{settings.AreaTop:F0} {settings.AreaWidth:F0}x{settings.AreaHeight:F0}"
                + $" rot={settings.RotationDegrees:F0} inv={settings.InvertX}/{settings.InvertY}"
                + $" tipDown={settings.TipDownOnContact} mode={settings.ActivationMode} backend={settings.OutputBackend}";
            settings.AreaLeft = 0;
            settings.AreaTop = 0;
            settings.AreaWidth = 100;
            settings.AreaHeight = 100;
            settings.RotationDegrees = 0;
            settings.InvertX = false;
            settings.InvertY = false;
            settings.TipDownOnContact = false;
            settings.ActivationMode = ActivationPolicy.Whitelist;
            settings.OutputBackend = "vmulti";
            settings.SafeMode = true;
            AppLog.Write("SAFE MODE: ignoring stored mapping and click settings (" + saved + ")");
        }

        // Clamp whatever came out of the file to the ranges the UI offers, so a hand-edited or
        // half-written profile cannot ask for a rotation the preview never shows.
        settings.RotationDegrees = Math.Clamp(settings.RotationDegrees, -45, 45);
        settings.PenPressure = Math.Clamp(settings.PenPressure, 1, 8191);
        settings.AreaWidth = Math.Clamp(settings.AreaWidth, 1, 100);
        settings.AreaHeight = Math.Clamp(settings.AreaHeight, 1, 100);
        settings.AreaLeft = Math.Clamp(settings.AreaLeft, 0, 99);
        settings.AreaTop = Math.Clamp(settings.AreaTop, 0, 99);

        // A sliver of a region (or one that starts at the very edge) makes the pen usable only in a tiny
        // corner, which reads as "the touchpad stopped working". Fall back to the full area and say so.
        var keptFraction = settings.AreaWidth / 100d * settings.AreaHeight / 100d;
        if (!ForceSafeMode && (keptFraction < 0.05 || settings.AreaLeft + settings.AreaWidth > 100
            || settings.AreaTop + settings.AreaHeight > 100))
        {
            AppLog.Write($"mapping area looked unusable ({settings.AreaLeft},{settings.AreaTop} "
                + $"{settings.AreaWidth}x{settings.AreaHeight}); falling back to the full area");
            settings.AreaLeft = 0;
            settings.AreaTop = 0;
            settings.AreaWidth = 100;
            settings.AreaHeight = 100;
            settings.AreaRecovered = true;
        }

        var migration = SettingsMigration.Apply(settings.SchemaVersion, settings.TipDownOnContact);
        if (migration.Changed)
        {
            var wasPressingTip = settings.TipDownOnContact;
            settings.TipDownOnContact = migration.TipDownOnContact;
            settings.SchemaVersion = migration.SchemaVersion;
            AppLog.Write($"settings migrated to schema {migration.SchemaVersion}: "
                + $"tipDown {wasPressingTip} -> {migration.TipDownOnContact} (move-only)");
            try { Save(settings); } catch { }
        }

        return settings;
    }

    /// <summary>Copies the profile that is about to be replaced, so a bad save can be undone by hand.</summary>
    private static void BackupExisting()
    {
        try
        {
            if (!File.Exists(FilePath))
                return;

            var backup = Path.Combine(DirectoryPath, "settings.json.bak");
            File.Copy(FilePath, backup, overwrite: true);
        }
        catch
        {
            // A backup that cannot be written must never stop the settings themselves from being saved.
        }
    }

    private static bool _safeModeWriteLogged;

    public static void Save(AppSettings settings)
    {
        if (ForceSafeMode)
        {
            // Safe mode is a rescue session: the profile on disk must survive it untouched so the user can
            // restart normally once the cause is fixed.
            if (!_safeModeWriteLogged)
            {
                _safeModeWriteLogged = true;
                AppLog.Write("SAFE MODE: not writing settings (the stored profile is left as it was)");
            }

            return;
        }

        Directory.CreateDirectory(DirectoryPath);
        BackupExisting();
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options), new UTF8Encoding(false));
        File.Move(temp, FilePath, true);
    }
}

internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Touchpad2Tablet";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        var value = key?.GetValue(ValueName) as string;
        var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";
        return !string.IsNullOrWhiteSpace(value) && value.Contains(exe, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true)
            ?? throw new InvalidOperationException("无法打开当前用户的 Windows 启动项。");

        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(exe))
            throw new InvalidOperationException("无法确定程序路径。");

        key.SetValue(ValueName, $"\"{exe}\" --minimized");
    }
}

internal static class CoordinateMapper
{
    public static (double X, double Y) Map(TouchPoint point, AppSettings settings) =>
        AreaMapper.Map(point.X / 65535d, point.Y / 65535d, new AreaMapping(
            settings.AreaLeft / 100d,
            settings.AreaTop / 100d,
            settings.AreaWidth / 100d,
            settings.AreaHeight / 100d,
            settings.InvertX,
            settings.InvertY,
            settings.RotationDegrees));
}

/// <summary>
/// The last point the backend actually received, next to what produced it. A "the cursor is in the wrong
/// place" report is only actionable when raw, normalised, area-mapped and published values are all visible.
/// </summary>
/// <summary>
/// One published point with both ends of the chain. Immutable and swapped as a single reference, so a reader
/// can never see the raw value of one frame next to the mapped value of another. Units are in the names:
/// <c>U16</c> is the 0..65535 normalised range, <c>01</c> the 0..1 fraction the backends take.
/// </summary>
internal sealed record PublishedSample(
    ushort NormalizedU16X, ushort NormalizedU16Y,
    uint RawUsageX, uint RawUsageY,
    double Mapped01X, double Mapped01Y,
    double Published01X, double Published01Y,
    string Backend, bool Tip, int SessionGeneration, string? DevicePath, DateTimeOffset AtUtc);

/// <summary>Result of the user-invoked observation window, carried into the report.</summary>
internal sealed record DiagnosticDiagnoseSample(
    DateTimeOffset AtUtc,
    string Severity,
    string Code,
    string Message,
    long Frames,
    long WithContact,
    long EmptyFrames,
    long SingleFrames,
    long MultiFrames,
    int? ReportLength);

/// <summary>Live state at the moment the report was produced, so it can explain "it does nothing".</summary>
internal sealed record DiagnosticRuntime(
    bool Capturing,
    string OutputBackend,
    string VirtualTabletState,
    string SelectedDeviceName,
    int DeviceCount,
    long Frames,
    long SingleFrames,
    long MultiFrames,
    long PenWrites,
    long GateSuppressed,
    long GatePassed,
    long GatePromoted,
    string GateState,
    string? LastInputError,
    DateTimeOffset? CaptureStartedAtUtc,
    string? ReceiverStartupError,
    bool ServiceActive,
    bool TestListening,
    bool EmergencyPaused,
    bool ReceiverAlive,
    PublishedSample? Published,
    int SessionGeneration,
    /// <summary>The backend actually in use; differs from the configured one during a temporary fallback.</summary>
    string EffectiveBackend,
    bool GateAvailable,
    long GateAwayFromPen,
    long GatePromotedButtons,
    long GateAtPen,
    double ActivationLatencyMs,
    double DeactivationLatencyMs,
    double ProcessCpuMs,
    double SessionCpuMs,
    int ThreadCount,
    int HandleCount,
    double WorkingSetMb,
    double PrivateMb);

internal static class DiagnosticReportService
{
    public static (string Json, string FilePath) Generate(
        AppSettings settings,
        IReadOnlyCollection<TouchpadDevice> devices,
        DiagnosticRuntime? runtime = null,
        byte[]? firstRawReport = null,
        ContactReport? contactReport = null,
        IReadOnlyList<DiagnosticFinding>? verdict = null,
        DiagnosticDiagnoseSample? diagnose = null)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.1.0";
        var report = new
        {
            schemaVersion = 9,
            generatedAtUtc = DateTimeOffset.UtcNow,
            application = new { name = "Touchpad2Tablet", version },
            system = new
            {
                os = RuntimeInformation.OSDescription,
                osVersion = Environment.OSVersion.Version.ToString(),
                framework = RuntimeInformation.FrameworkDescription,
                architecture = RuntimeInformation.OSArchitecture.ToString()
            },
            touchpads = devices.Select(device => new
            {
                name = device.Name,
                vendorId = $"0x{device.Vendor:X4}",
                productId = $"0x{device.Product:X4}",
                // Raw Input only hands us PTP devices, so the top-level collection is Digitizer/TouchPad
                // by construction. Named as expected values so the report never looks like a measurement.
                expectedUsagePage = "0x000D",
                expectedUsage = "0x0005",
                inputReportLength = device.InputLength,
                physicalWidthMm = device.Width,
                physicalHeightMm = device.Height,
                // Which one the app is listening to, and whether it is the integrated panel or a USB
                // receiver: two "touchpads" in a report without that distinction cannot be triaged.
                selected = string.Equals(device.Path, settings.SelectedDevicePath, StringComparison.OrdinalIgnoreCase),
                connection = device.Path.Contains("VID_", StringComparison.OrdinalIgnoreCase)
                    ? "usb"
                    : "integrated (HIDI2C)",
                structure = new
                {
                    contactLinks = device.Axes.Where(a => a.Usage == 0x30).Select(a => a.Link).Distinct().Count(),
                    reportIds = device.Fields.Select(f => (int)f.Report).Distinct().ToArray(),
                    fieldCount = device.Fields.Count,
                    hasTipSwitch = device.Fields.Any(f => f.Page == 0x0D && f.Usage == 0x42 && f.Button),
                    hasContactId = device.Fields.Any(f => f.Page == 0x0D && f.Usage == 0x51 && !f.Button),
                    hasContactCount = device.Fields.Any(f => f.Page == 0x0D && f.Usage == 0x54 && !f.Button),
                    hasConfidence = device.Fields.Any(f => f.Page == 0x0D && f.Usage == 0x47 && f.Button),
                    hasScanTime = device.Fields.Any(f => f.Page == 0x0D && f.Usage == 0x56 && !f.Button)
                },
                observed = new
                {
                    rawReports = device.RawReports,
                    framesDecoded = device.FramesDecoded,
                    framesWithNoContacts = device.EmptyFrames,
                    maxContactsSeen = device.MaxContactsSeen,

                    // Why reports never reached the decoder.
                    shortPackets = device.ShortPackets,
                    handleMismatchDrops = device.HandleMismatchDrops,
                    malformedReports = device.MalformedReports,
                    unexpectedReportLengths = device.UnexpectedReportLengths,

                    // Why the decoder produced nothing, by branch.
                    noMatchingSlots = device.NoMatchingSlots,
                    noContactCountField = device.NoContactCountField,
                    noContactCountValue = device.NoContactCountValue,
                    reportIdFallbackUsed = device.DecodeReportIds,

                    // Frame assembly: the counts these devices disagree about.
                    impossibleCounts = device.Frames.ImpossibleCounts,
                    // These two are expected conditions on some hardware, not faults: they are named for
                    // what was observed so a reader does not hunt for a bug that is not there.
                    duplicateContactsIgnored = device.Frames.DuplicateContactsIgnored,
                    declaredCountMismatches = device.Frames.DeclaredCountMismatches,
                    slotUsagesFailed = device.SlotUsagesFailed,
                    slotValueMissing = device.SlotValueMissing,
                    reportsWithNoDecodableContact = device.NoContactsDecoded,

                    firstReportAtUtc = device.FirstReportAtUtc,
                    lastReportAtUtc = device.LastReportAtUtc,

                    // Descriptor summary: tells two touchpads that look alike apart, and says whether the
                    // contact fields live in one link collection or many.
                    descriptor = new
                    {
                        // Stable across machines: derived from the field list, not from the local HID parser.
                        fieldSignature = device.Signature,
                        // Nodes in the whole descriptor; the per-contact count is structure.contactLinks.
                        linkCollectionNodes = device.LinkCollectionNodes,
                        declaredInputBytes = device.DeclaredInputBytes,
                        // Declared versus seen: a device whose buffer omits the report id shows one byte less.
                        observedInputBytes = device.ObservedReportLength,
                        reportIdPrefixPresent = device.DeclaredInputBytes == 0 || device.ObservedReportLength is null
                            ? (bool?)null
                            : device.DeclaredInputBytes == device.ObservedReportLength
                    },

                    // Raw usage next to what it was mapped to: a "pointer is in the wrong place" report is
                    // only actionable when both sides of the conversion are visible.
                    lastSample = device.LastRawX is null ? null : new
                    {
                        rawX = device.LastRawX,
                        rawY = device.LastRawY,
                        normalizedX = device.LastNormalizedX,
                        normalizedY = device.LastNormalizedY,
                        declaredAxisMinX = device.LastAxisMinX,
                        declaredAxisMaxX = device.LastAxisMaxX
                    }
                },
                axes = device.Axes.Select(axis => new
                {
                    axis.Link,
                    usage = $"0x{axis.Usage:X4}",
                    axis.Min,
                    axis.Max,
                    axis.PhysicalMin,
                    axis.PhysicalMax,
                    axis.Units,
                    axis.Exponent,
                    axis.ReportId,
                    axis.BitSize
                }).ToArray()
            }).ToArray(),
            settings = new
            {
                areaLeft = settings.AreaLeft,
                areaTop = settings.AreaTop,
                areaWidth = settings.AreaWidth,
                areaHeight = settings.AreaHeight,
                invertX = settings.InvertX,
                invertY = settings.InvertY,
                startWithWindows = settings.StartWithWindows,
                startMinimized = settings.StartMinimized,
                closeToTray = settings.CloseToTray,
                activationMode = settings.ActivationMode,
                selectedDevicePath = settings.SelectedDevicePath,
                tipDownOnContact = settings.TipDownOnContact,
                suppressNativeMouseMove = settings.SuppressNativeMouseMove,
                outputBackend = settings.OutputBackend,
                outputMonitorMode = settings.OutputMonitorMode,
                rotationDegrees = settings.RotationDegrees,
                penPressure = settings.PenPressure,
                usbipClientFound = VirtualTabletBackend.ClientPath is not null
            },
            // One word first: per-item verdicts alone make "nothing is wrong" look like "many notes".
            status = DiagnosticAnalyzer.OverallStatus(verdict ?? Array.Empty<DiagnosticFinding>()),
            counts = new
            {
                high = verdict?.Count(f => f.Severity == DiagnosticAnalyzer.High) ?? 0,
                medium = verdict?.Count(f => f.Severity == DiagnosticAnalyzer.Medium) ?? 0,
                info = verdict?.Count(f => f.Severity == DiagnosticAnalyzer.Info) ?? 0
            },
            // The observation window's numbers, structured, so a reader can check the conclusion instead of
            // trusting the sentence it produced.
            diagnose = diagnose is { } sample
                ? new
                {
                    atUtc = sample.AtUtc,
                    severity = sample.Severity,
                    code = sample.Code,
                    message = sample.Message,
                    frames = sample.Frames,
                    framesWithContact = sample.WithContact,
                    emptyFrames = sample.EmptyFrames,
                    singleFrames = sample.SingleFrames,
                    multiFrames = sample.MultiFrames,
                    reportLength = sample.ReportLength
                }
                : null,
            verdict = verdict?.Select(finding => new
            {
                severity = finding.Severity,
                code = finding.Code,
                message = finding.Message
            }).ToArray(),
            inputRegistration = new
            {
                attempted = TouchpadReceiver.LastRegistration.Attempted,
                succeeded = TouchpadReceiver.LastRegistration.Succeeded,
                win32Error = TouchpadReceiver.LastRegistration.Win32Error
            },
            discovery = new
            {
                rawDevices = TouchpadDiscovery.RawDevices,
                nonHidDevices = TouchpadDiscovery.NonHidDevices,
                hidDevices = TouchpadDiscovery.HidDevices,
                accepted = TouchpadDiscovery.Accepted,
                discoveredAtUtc = TouchpadDiscovery.DiscoveredAtUtc,
                rejectedCount = TouchpadDiscovery.Rejected.Count + TouchpadDiscovery.RejectedNotListed,
                rejectedNotListed = TouchpadDiscovery.RejectedNotListed,
                rejected = TouchpadDiscovery.Rejected.ToArray()
            },
            runtime = runtime is null ? null : new
            {
                capturing = runtime.Capturing,
                outputBackend = runtime.OutputBackend,
                virtualTablet = runtime.VirtualTabletState,
                selectedDevice = runtime.SelectedDeviceName,
                deviceCount = runtime.DeviceCount,
                mouseFilter = runtime.GateState,
                frames = runtime.Frames,
                singleFrames = runtime.SingleFrames,
                multiFrames = runtime.MultiFrames,
                penWrites = runtime.PenWrites,
                gateSuppressed = runtime.GateSuppressed,
                gatePassed = runtime.GatePassed,
                gatePromoted = runtime.GatePromoted,
                effectiveBackend = runtime.EffectiveBackend,
                gateAvailable = runtime.GateAvailable,
                // Every suppression should be attributable; a report where the parts do not add up means the
                // filter has a path nobody documented.
                gateAwayFromPen = runtime.GateAwayFromPen,
                gatePromotedButtons = runtime.GatePromotedButtons,
                gateAtPen = runtime.GateAtPen,
                // What the player actually feels: focus change -> pen available (and the reverse).
                activationLatencyMs = runtime.ActivationLatencyMs < 0 ? (double?)null : Math.Round(runtime.ActivationLatencyMs, 0),
                deactivationLatencyMs = runtime.DeactivationLatencyMs < 0 ? (double?)null : Math.Round(runtime.DeactivationLatencyMs, 0),
                lastInputError = runtime.LastInputError,
                captureStartedAtUtc = runtime.CaptureStartedAtUtc,
                receiverStartupError = runtime.ReceiverStartupError,
                serviceActive = runtime.ServiceActive,
                testListening = runtime.TestListening,
                emergencyPaused = runtime.EmergencyPaused,
                receiverAlive = runtime.ReceiverAlive,
                // Our own cost, so "the game drops frames" can be answered with a number instead of a guess.
                processCpuMs = Math.Round(runtime.ProcessCpuMs, 0),
                sessionCpuMs = Math.Round(runtime.SessionCpuMs, 0),
                threadCount = runtime.ThreadCount,
                handleCount = runtime.HandleCount,
                workingSetMb = runtime.WorkingSetMb,
                privateMb = runtime.PrivateMb
            },
            lastPublished = runtime?.Published is { } published
                ? new
                {
                    rawUsageX = published.RawUsageX,
                    rawUsageY = published.RawUsageY,
                    normalizedU16X = published.NormalizedU16X,
                    normalizedU16Y = published.NormalizedU16Y,
                    mapped01X = Math.Round(published.Mapped01X, 5),
                    mapped01Y = Math.Round(published.Mapped01Y, 5),
                    published01X = Math.Round(published.Published01X, 5),
                    published01Y = Math.Round(published.Published01Y, 5),
                    backend = published.Backend,
                    tip = published.Tip,
                    devicePathSelected = published.DevicePath is not null,
                    atUtc = published.AtUtc,
                    outputMonitorMode = settings.OutputMonitorMode,
                    outputMonitorIndex = settings.OutputMonitorIndex,
                    stale = published.SessionGeneration != runtime.SessionGeneration
                }
                : null,
            firstDecodedContactReport = contactReport is { } contactSample
                ? new
                {
                    length = contactSample.Bytes.Length,
                    points = contactSample.Points,
                    atUtc = contactSample.AtUtc,
                    hex = System.Convert.ToHexString(
                        contactSample.Bytes.AsSpan(0, Math.Min(contactSample.Bytes.Length, 64)))
                }
                : null,
            firstRawReport = firstRawReport is { Length: > 0 }
                ? new
                {
                    length = firstRawReport.Length,
                    hex = System.Convert.ToHexString(firstRawReport.AsSpan(0, Math.Min(firstRawReport.Length, 64)))
                }
                : null,
            privacy = new
            {
                // The settings block carries the selected device path and lastSample carries coordinates;
                // claiming otherwise in the same document would be a lie.
                devicePathsIncluded = true,
                foregroundApplicationPathsIncluded = false,
                applicationRuleListsIncluded = false,
                serialNumbersIncluded = false,
                userNameIncluded = false,
                machineNameIncluded = false,
                rawInputReportsIncluded = firstRawReport is { Length: > 0 },
                touchCoordinatesIncluded = true,
                networkInformationIncluded = false
            }
        };

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        var reportDirectory = Path.Combine(SettingsStore.DirectoryPath, "Reports");
        Directory.CreateDirectory(reportDirectory);
        var fileName = $"Touchpad2Tablet-diagnostic-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json";
        var filePath = Path.Combine(reportDirectory, fileName);
        File.WriteAllText(filePath, json, new UTF8Encoding(false));
        return (json, filePath);
    }
}

internal static class ReportSubmissionService
{
    public static string BuildIssueUrl(IReadOnlyCollection<TouchpadDevice> devices)
    {
        var device = devices.FirstOrDefault();
        var title = device is null
            ? "[Compatibility] No Precision Touchpad detected"
            : $"[Compatibility] {device.Name} ({device.Vendor:X4}:{device.Product:X4})";
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
        var body =
            "## What happened?\n\n<!-- Describe what does not work. -->\n\n"
            + "## Expected behavior\n\n<!-- What did you expect? -->\n\n"
            + "## Diagnostic report\n\nPlease attach the JSON diagnostic report generated by Touchpad2Tablet. "
            + "The app does not upload it automatically; review the report locally and attach it yourself.\n\n"
            + $"- App version: {version}\n- Detected Precision Touchpads: {devices.Count}\n";

        return "https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?title="
            + Uri.EscapeDataString(title)
            + "&body="
            + Uri.EscapeDataString(body);
    }
}
