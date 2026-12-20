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

    /// <summary>How many times a failed VMulti device was reopened without asking the player.</summary>
    private const int MaxVMultiAutoRetries = 3;

    private int _vmultiAutoRetries;

    /// <summary>How long a lost foreground is tolerated before capture stops and the tablet detaches.</summary>
    private static readonly TimeSpan DeactivationGrace = TimeSpan.FromMilliseconds(500);

    private long _pendingDeactivationMs;
    private readonly object _outputLock = new();
    private bool CanPublish => _serviceActive && TouchpadControl.Enabled && Volatile.Read(ref _pendingDeactivationMs) == 0;
    private string DisplayMode => TouchpadControl.Enabled ? _settings.ActivationMode : ActivationPolicy.AlwaysOff;
    private bool _syncingMode;
    private bool _vmultiBlockedLogged;
    // Session counters: a single finger touch must leave hard evidence in the log.
    private long _frameCount;
    private long _singleFrames;
    private long _multiFrames;

    /// <summary>Frames in the current session that decoded to no contact at all.</summary>
    private long _emptyFrames;
    private long _rawReportBase;
    private long _declaredMismatchBase;
    private (long Handle, long Slots, long Count, long Missing) _decodeBase;
    private long _penWrites;
    private long _unchangedPenFrames;
    private long _lastTracedReportTick;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private const int FrameLatencyMask = 255;
    private readonly int[] _frameLatencyMicroseconds = new int[256];
    private int _frameLatencyIndex;
    private long _lastStatsFrames;
    private long _lastStatsPenWrites;
    private bool _lastTouchpadEnabled = true;
    private Forms.NotifyIcon? _tray;

    /// <summary>Last footer text seen, so its age can be measured without touching every call site.</summary>
    private string? _footerStatusText;
    private long _footerStatusChangedAt;

    /// <summary>Tray counterpart of the emergency hotkey; null until the tray is built.</summary>
    private Forms.ToolStripMenuItem? _trayPauseItem;
    private readonly Dictionary<string, Forms.ToolStripMenuItem> _trayModeItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _activationTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private ForegroundApplicationMonitor? _foregroundMonitor;
    private ForegroundApplication? _foregroundApplication;
    private ForegroundApplication? _lastExternalForegroundApplication;
    private bool _foregroundIsSelf;
    private volatile bool _serviceActive;
    /// <summary>Set while the session is locked or the machine is suspending.</summary>
    private bool _sessionSuspended;
    /// <summary>Environment.TickCount64 of the last frame that produced a pen write.</summary>
    private long _lastPenWriteTick;
    private bool _penHeldStale;

    /// <summary>
    /// The area and transforms the frame path maps with, replaced as a whole on every change.
    /// Reading the four settings fields individually raced the UI thread; this does not.
    /// </summary>
    /// <summary>
    /// The area snapshot behind a reference swap: a 48-byte struct assignment is not atomic, so a frame
    /// could be mapped with the new left edge and the old width.
    /// </summary>
    private readonly AreaSnapshotHolder _areaSnapshot = new(CoordinateMapper.Snapshot(new AppSettings()));

    /// <summary>The contact the pen is currently pressing on; null means "no finger bound".</summary>
    private uint? _penContactId;

    /// <summary>Set by a multi-touch frame: the next press must come from a clean single finger.</summary>
    private bool _penAwaitCleanContact;

    /// <summary>True once the "resting finger" case has been logged, so it appears once per silence.</summary>
    private bool _staleContactNoted;

    /// <summary>A pen write slower than this is worth a log line; anything below is normal device latency.</summary>
    private const double SlowPenWriteMilliseconds = 4;

    /// <summary>Longest gap between two pen writes this session, in milliseconds.</summary>
    private int _longestPenGapMs;

    /// <summary>Pen writes slower than the threshold this session.</summary>
    private long _slowPenWrites;

    /// <summary>Tick of the last slow-write line, so a stuck device cannot fill the log.</summary>
    private long _lastSlowWriteLogTick;


    /// <summary>
    /// Tick when the current lift was deferred, or <see cref="long.MinValue"/>. Touch-clicks mode waits a moment
    /// before lifting so that one stray empty frame in the middle of a stroke does not become a click.
    /// </summary>
    private long _liftDeferredAtTick = long.MinValue;

    /// <summary>Fires when a deferred lift is confirmed; created on demand and stopped after each use.</summary>
    private DispatcherTimer? _liftTimer;
    /// <summary>Set when the touchpad reported its own removal; cleared by a device refresh.</summary>
    private bool _deviceRemoved;
    private string? _lastInputError;

    private readonly SessionSample<PublishedSample> _lastPublished = new();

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

    /// <summary>How many times the recovery loop has looked for the missing touchpad this episode.</summary>
    private int _deviceRecoveryAttempts;
    private DateTime _deviceRecoveryLastLogUtc;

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

    /// <summary>When the last window conclusion was taken, on the clock that only moves forward.</summary>
    private long _lastDiagnoseAtMs;
    private TouchpadDevice? _diagnosedDevice;
    private int _diagnosedSession;
    private (long Frames, long WithContact, long Empty, long Single, long Multi, int? ReportLength) _lastDiagnoseStats;

    /// <summary>
    /// Set when the configured backend cannot be used right now (e.g. the tablet driver is busy). It is a session
    /// override only: the profile keeps the user's choice, and clearing it restores the configured backend.
    /// </summary>
    // Written by the backend worker thread and read by the UI thread; without volatile the header could keep
    // reading a stale null and claim the configured backend while the pen is in use.
    private volatile string? _effectiveBackendOverride;

    /// <summary>The backend actually in use: the configured one unless a temporary override is in effect.</summary>
    private string _activeGame = "";
    private uint? _activeGamePid;
    private DiagnosticFacts? _gameBaseline;
    private bool _activeOverride;
    private volatile bool _gameUsesPen;
    private bool? _penReady;
    private string PreferredBackend => _gameUsesPen ? "vmulti" : _settings.AutomaticGameOutput ? "tablet" : _settings.OutputBackend;
    private string EffectiveBackend => _effectiveBackendOverride ?? PreferredBackend;

    /// <summary>False until the first device enumeration finished; the first-run note waits for it.</summary>
    private bool _devicesEnumerated;
    private string? _liveHintAction;

    /// <summary>Log-friendly gate counter: "n/a" when the filter is not running, instead of an empty value.</summary>
    private static string GateCount(long? count) => count?.ToString() ?? "n/a";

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

    // Serialize frame publication with session invalidation. Never hold this lock during driver I/O.
    private readonly object _frameStateLock = new();
    private TouchFrame? _pendingPreview;

    private TouchFrame? ReadPreview()
    {
        lock (_frameStateLock) return _pendingPreview;
    }

    private bool _updateCheckRunning;
    /// <summary>
    /// True while the user is running the touch test from the device page. It listens to the touchpad and
    /// drives the preview, but never opens an output backend and never installs the mouse filter, so it is
    /// independent of the activation mode.
    /// </summary>
    private bool _testListening;
    private string? _checklistSignature;
    /// <summary>Snapshot of everything <see cref="UpdateActivationStatus"/> renders.</summary>
    private (bool Active, bool MappingEnabled, int Output, string Mode, uint ForegroundPid, bool DeviceRemoved, string BackendOverride, bool? Shortcut, int ShortcutError, GameRouting Rules) _renderedStatus;
    /// <summary>The device name on screen last, so changing device still repaints.</summary>
    private string _renderedDeviceName = string.Empty;
    private long _lastTraceLogMs;
    private int _firstFrameLogged;
    private int _firstContactLogged;
    private int _firstWriteLogged;
    private int _deviceRecoveryProbeRunning;
    private long _checkTopologyAfter;
    private bool _refreshWhenIdle;
    private int _enumerationGeneration;

    /// <summary>Bumped per capture session; a reader from an older one must not drive the pen.</summary>
    private int _frameGeneration;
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
    private long _tabletRetryAtMs;
    /// <summary>How many consecutive tablet retries were attempted for this activation.</summary>
    private int _tabletRetryAttempts;
    private long _penProbeAtMs;
    private OutputFault _outputFault;
    private bool _receiverStartFailed;
    /// <summary>When the next capture-start attempt is allowed after a failure (5s cooldown).</summary>
    private long _receiverRetryAfterMs;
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
        var setup = DriverSetup.FromArguments(Environment.GetCommandLineArgs());
        if (setup?.Pen == true) _setup.PenFailure = setup;
        else _setup.TabletFailure = setup;
        InitializeComponent();
        LanguagePicker.SelectedValue = LanguagePreference.Current;
        LanguagePicker.SelectionChanged += ChangeLanguage;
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
        menu.Items.Add(L10n.T("打开主界面"), null, (_, _) => Dispatcher.BeginInvoke(new Action(ShowFromTray)));

        var modeMenu = new Forms.ToolStripMenuItem(L10n.T("运行模式"));
        AddTrayMode(modeMenu, ActivationPolicy.AlwaysOn, L10n.T("总是开启"));
        AddTrayMode(modeMenu, ActivationPolicy.Whitelist, L10n.T("程序白名单"));
        AddTrayMode(modeMenu, ActivationPolicy.Blacklist, L10n.T("程序黑名单"));
        AddTrayMode(modeMenu, ActivationPolicy.AlwaysOff, L10n.T("总是关闭"));
        menu.Items.Add(modeMenu);
        menu.Items.Add(new Forms.ToolStripSeparator());

        // The hotkey verdict tells the player "pause from the tray menu when Ctrl+Alt+F12 is taken". Until now
        // that menu had no such item, so the advice pointed at nothing.
        _trayPauseItem = new Forms.ToolStripMenuItem(L10n.T("暂停映射")) { CheckOnClick = false };
        _trayPauseItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ToggleEmergencyPause));
        menu.Items.Add(_trayPauseItem);

        menu.Items.Add(L10n.T("检查更新…"), null,
            (_, _) => Dispatcher.BeginInvoke(new Action(() => _ = CheckForUpdatesAsync(trayInitiated: true))));
        menu.Items.Add(L10n.T("退出"), null, (_, _) => Dispatcher.BeginInvoke(new Action(ExitApplication)));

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

    /// <summary>
    /// The status line reports an event, not a fact. Without this it followed the player from tab to tab and read
    /// as current state long after it stopped being true.
    /// </summary>
    private void ExpireFooterStatus()
    {
        var now = Environment.TickCount64;
        var text = FooterStatus.Text;

        if (!string.Equals(text, _footerStatusText, StringComparison.Ordinal))
        {
            _footerStatusText = text;
            _footerStatusChangedAt = now;
            return;
        }

        if (FooterStatusLifetime.ShouldClear(text, _footerStatusChangedAt, now))
        {
            FooterStatus.Text = "";
            _footerStatusText = "";
            _footerStatusChangedAt = now;
        }
    }

    private void UpdateTrayTooltip()
    {
        if (_tray is null)
            return;

        var text = TrayTooltip.Build(
            capturing: _serviceActive,
            emergencyPaused: !TouchpadControl.Enabled,
            outputConnected: _tablet is { IsRunning: true } || _vmultiOutput is not null,
            foreground: _foregroundApplication?.ProcessName,
            deviceRemoved: _deviceRemoved);

        if (_tray.Text != text)
            _tray.Text = text;
    }

    /// <summary>
    /// The same brake the hotkey pulls, reachable without the hotkey.
    ///
    /// The hotkey also synthesises an empty frame, which is what makes the output path lift the pen. Doing only the flag
    /// here left the pen held down until the next frame arrived - and a still finger produces no frames at all, so the
    /// player sat in a state the interface calls "paused" while the game kept receiving a drag. The release is done
    /// directly instead of relying on a frame that may never come.
    /// </summary>
    private void ToggleEmergencyPause()
    {
        TouchpadControl.Enabled = !TouchpadControl.Enabled;
        TouchpadControl.Reset();

        var paused = !TouchpadControl.Enabled;
        AppLog.Write(paused ? "emergency pause: on (pen released)" : "emergency pause: off");

        if (paused)
        {
            ReleasePenNow();
            _mouseGate?.ReleasePen();
        }

        SyncActivationModeOptions();
        UpdateTrayModeChecks();
        UpdateTrayPauseItem();
        UpdateActivationStatus();
        UpdateIndicator();
        UpdateDriverPrompt();
        UpdateChecklist(force: true);
    }

    /// <summary>Lifts the pen through whichever backend is live, without waiting for a frame.</summary>
    private void ReleasePenNow()
    {
        _liftTimer?.Stop();
        lock (_outputLock)
        {
            _liftDeferredAtTick = long.MinValue;
            _tabletHasPosition = false;
            _penHeldStale = true;
            _penClicks.TryEndContact(out _, out _);
            _penContactId = null;
            _penAwaitCleanContact = false;
            try
            {
                _tablet?.Release();
                _vmultiOutput?.Release();
            }
            catch (Exception ex)
            {
                AppLog.Write("pen release failed: " + LogSafeException.Describe(ex));
            }
        }
    }

    private void UpdateTrayPauseItem()
    {
        if (_trayPauseItem is null)
            return;

        var paused = !TouchpadControl.Enabled;
        _trayPauseItem.Text = paused ? L10n.T("恢复映射") : L10n.T("暂停映射");
        _trayPauseItem.Checked = paused;
        _trayPauseItem.Enabled = _settings.ActivationMode != ActivationPolicy.AlwaysOff;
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
            item.Checked = string.Equals(DisplayMode, mode, StringComparison.OrdinalIgnoreCase);
    }

    private void LoadSettings()
    {
        // Published before anything can produce a frame: an update happens on every SaveSettings too, but the
        // first frame must never map against an empty area.

        _loading = true;
        // A new install folder leaves the Run value pointing at the old executable, where it either launches the
        // wrong copy or nothing at all - silently, at every login. Repair it instead of letting the checkbox
        // quietly disagree with the registry.
        if (_settings.StartWithWindows && StartupManager.PointsSomewhereElse())
        {
            try
            {
                StartupManager.SetEnabled(true);
                AppLog.Write("startup entry pointed at another copy; rewritten for this installation");
            }
            catch (Exception ex)
            {
                AppLog.Write("startup entry repair failed: " + LogSafeException.Describe(ex));
            }
        }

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
        ShowIndicatorCheckBox.IsChecked = _settings.ShowGameIndicator;
        AutoTouchpadCheck.IsChecked = _settings.AutomaticTouchpad;
        SuppressNativeCheckBox.IsChecked = _settings.SuppressNativeMouseMove;
        _penClicks.Mode = _settings.TipDownOnContact ? PenClickMode.ContactClicks : PenClickMode.MoveOnly;

        AreaLeftSlider.Value = Math.Clamp(_settings.AreaLeft, 0, 95);
        AreaTopSlider.Value = Math.Clamp(_settings.AreaTop, 0, 95);
        AreaWidthSlider.Maximum = Math.Max(5, 100 - AreaLeftSlider.Value);
        AreaHeightSlider.Maximum = Math.Max(5, 100 - AreaTopSlider.Value);
        AreaWidthSlider.Value = Math.Clamp(_settings.AreaWidth, 5, AreaWidthSlider.Maximum);
        AreaHeightSlider.Value = Math.Clamp(_settings.AreaHeight, 5, AreaHeightSlider.Maximum);
        UpdateRangeLabels();
        BackendCombo.SelectedValue = _settings.AutomaticGameOutput ? "auto" : string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
            ? "tablet"
            : "vmulti";
        RefreshMonitorChoices();
        RotationSlider.Value = Math.Clamp(_settings.RotationDegrees, RotationSlider.Minimum, RotationSlider.Maximum);
        RotationValue.Text = $"{RotationSlider.Value:F0}°";
        UpdateAreaPreview();
        UpdateBackendDetail();
        _loading = false;

        // Seeded before any frame can arrive, and refreshed on every SaveSettings.
        _areaSnapshot.Publish(CoordinateMapper.Snapshot(_settings));
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        EnableDarkTitleBar();
        InitializePauseShortcut();
        // Core cannot see the app's log, so hand it the sink: otherwise the gate's only warning is compiled out.
        NativeMouseGate.Log = message => AppLog.Write(message);

        AppLog.Write($"started version={Assembly.GetExecutingAssembly().GetName().Version} "
            + $"pid={Environment.ProcessId} session={Process.GetCurrentProcess().SessionId}");
        var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
        AppLog.Write($"display: virtual screen {screenWidth}x{screenHeight} at ({screenX},{screenY}), "
            + $"dpi={PointerInterop.WindowDpi(new System.Windows.Interop.WindowInteropHelper(this).Handle)} (the size above is what this process sees)");
        // A previous run may have been killed while the tablet was attached. Clear that before anything else,
        // otherwise the game keeps a display that never reports.
                _ = Task.Run(() =>
        {
            VirtualTabletBackend.CleanUpLeftoverDevice();

            // The answer decides whether the repair card is offered, so the screen has to be told.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_setup.TabletFailure is { Pen: false } && VirtualTabletBackend.ClientInstalled
                    && !VirtualTabletBackend.DriverUnresponsive && !_preparingTablet && !_tabletInstallPending)
                    _setup.TabletFailure = null;
                UpdateBackendDetail();
                UpdateDriverPrompt();
                UpdateChecklist();
            }));
        });

        // Two copies take turns owning the single-instance lock, so the old build keeps the window while the new one
        // seems to do nothing. Say it once, in the log, with file names only.
        try
        {
            var running = Environment.ProcessPath ?? string.Empty;
            var other = Touchpad2Tablet.Core.Diagnostics.DuplicateCopy.FindOther(
                running,
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Touchpad2Tablet", "Touchpad2Tablet.exe"));

            if (other is not null)
                AppLog.Write("another copy of the program is installed: " + Path.GetFileName(other)
                    + " in a different folder; only the one that starts first gets the touchpad");
        }
        catch (Exception ex)
        {
            AppLog.Write("duplicate copy check skipped: " + LogSafeException.Describe(ex));
        }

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
            FooterStatus.Text = L10n.T("Touchpad2Tablet 已在系统托盘运行。");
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
            FooterStatus.Text = L10n.T("Windows 前台事件监听不可用，已启用低频备用检测：") + ex.Message;
            // Watchdog is started below even when the event hook succeeds.
        }

        _previewVisible = PreviewWanted;

        UpdateFirstRunNote();
        _ = RefreshEstellaAsync();
        _activationTimer.Start();
        ActivationTimer_Tick(this, EventArgs.Empty);
        if (_settings.WasCreated && !SettingsStore.ProfileCorrupt && !SettingsStore.ForceSafeMode)
            OfferTour();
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

    private GameIndicator? _indicator;
    private bool _indicatorFailed;

    private void IndicatorChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        _settings.ShowGameIndicator = ShowIndicatorCheckBox.IsChecked == true;
        _indicatorFailed = false;
        SaveSettings();
        UpdateIndicator();
    }

    private void UpdateIndicator()
    {
        if (_indicatorFailed) return;
        try
        {
            var game = _settings.ShowGameIndicator && !_allowExit && !_sessionSuspended && _serviceActive
                && _pendingDeactivationMs == 0 && _foregroundApplication is { } active
                ? ForegroundApplicationDetector.WindowFor(active.ProcessId) : IntPtr.Zero;
            if (game == IntPtr.Zero)
            {
                if (_indicator is { IsVisible: true }) _indicator.Hide();
                return;
            }
            _indicator ??= new GameIndicator(() => { HomeTab.IsSelected = true; ShowFromTray(); },
                (x, y) => { _settings.IndicatorX = x; _settings.IndicatorY = y; SaveSettings(); });
            _indicator.Present(game, _settings.IndicatorX, _settings.IndicatorY, !TouchpadControl.Enabled,
                _receiver is not null && _vmultiOutput is not null, _receiver is not null && _tablet is { IsRunning: true }, _pauseShortcut);
        }
        catch (Exception ex)
        {
            _indicator?.Hide();
            _indicatorFailed = true;
            AppLog.Write("indicator unavailable: " + LogSafeException.Describe(ex));
        }
    }

    private void ActivationTimer_Tick(object? sender, EventArgs e)
    {
        var foreground = ForegroundApplicationDetector.GetCurrent(out var isOwnProcess);
        if (foreground?.ProcessId != _foregroundApplication?.ProcessId
            && string.Equals(foreground?.ProcessName, "estella", StringComparison.OrdinalIgnoreCase))
            _ = RefreshEstellaAsync();
        if (foreground is { ExecutablePath: { } path }
            && (foreground.ProcessId != _foregroundApplication?.ProcessId || path != _foregroundApplication.ExecutablePath))
        {
            _ = InspectEditionAsync(path, foreground.ProcessId);
            _editionDeadline = _editionProbes.Contains(path) ? MonotonicClock.Deadline(250) : 0;
        }
        _foregroundIsSelf = isOwnProcess;
        _foregroundApplication = isOwnProcess ? null : foreground;
        if (foreground is not null)
            _lastExternalForegroundApplication = foreground;

        RecoverRemovedDeviceIfAny();
        EvaluateActivationState();
        RecoverOutputIfDue();
        UpdateIndicator();
        if (_recentCapture is { } previous && Environment.TickCount64 - previous.Time >= 120_000)
        {
            _recentCapture = null;
            UpdateLiveHint();
        }
    }

    /// <summary>
    /// After a touchpad is unplugged or disabled the watchdog deliberately refuses to reopen the dead handle.
    /// Without this the only way back was a manual refresh - so re-enumerate every couple of seconds and, when
    /// the same device is present again, rebuild the session by itself.
    /// </summary>
    private void RecoverRemovedDeviceIfAny()
    {
        if (_refreshWhenIdle && (_deviceRemoved || !_settings.AutomaticTouchpad))
            _refreshWhenIdle = false;
        if (_refreshWhenIdle && _receiver?.FirstContactReport == null)
        {
            RefreshDevices();
            return;
        }
        bool topology = _checkTopologyAfter != 0 && MonotonicClock.IsDue(_checkTopologyAfter);
        if (!topology && !DeviceRecovery.Due(_deviceRemoved, DateTime.UtcNow, _deviceRecoveryAfterUtc))
            return;

        // One probe at a time. The enumeration opens the registry and every device, and this method runs from a
        // 250 ms timer.
        if (Interlocked.CompareExchange(ref _deviceRecoveryProbeRunning, 1, 0) != 0)
            return;

        if (topology) _checkTopologyAfter = 0;
        var generation = _enumerationGeneration;
        var known = _devices.Select(d => (d.Handle, d.Path)).ToHashSet();
        bool removed = _deviceRemoved;
        bool automatic = _settings.AutomaticTouchpad;
        _deviceRecoveryAfterUtc = DateTime.UtcNow.Add(DeviceRecovery.RetryInterval);
        if (removed) _deviceRecoveryAttempts++;

        // Say it out loud, rate-limited: a user whose touchpad vanished needs to see the loop is still trying,
        // and the log is the only place that survives without a debugger.
        if (removed && (_deviceRecoveryAttempts == 1 || DateTime.UtcNow - _deviceRecoveryLastLogUtc > TimeSpan.FromSeconds(30)))
        {
            _deviceRecoveryLastLogUtc = DateTime.UtcNow;
            AppLog.Write($"device recovery attempt {_deviceRecoveryAttempts}: looking for the selected touchpad again");
        }

        var expectedPath = _settings.SelectedDevicePath;

        // Off the UI thread: this opens the registry and every HID device, and a pad that stays unplugged for hours
        // meant hours of that work on the thread that draws the window.
        Task.Run(() =>
        {
            var found = false;

            try
            {
                // Every enumerated device owns an unmanaged descriptor, so the ones that do not match must be
                // disposed too - otherwise a touchpad that stays unplugged leaks one block per device per retry.
                var devices = TouchpadNative.Enumerate().ToList();
                try
                {
                    found = removed
                        ? devices.Any(d => DeviceRecovery.CanRecover(d.Path, expectedPath, automatic,
                            d.Connection == TouchpadConnection.Receiver))
                        : topology && (automatic || known.Count == 0)
                            && !known.SetEquals(devices.Select(d => (d.Handle, d.Path)));
                }
                finally
                {
                    foreach (var device in devices) device.Dispose();
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("touchpad recovery probe failed: " + LogSafeException.Describe(ex));
            }
            finally
            {
                Volatile.Write(ref _deviceRecoveryProbeRunning, 0);
            }

            if (!found)
                return;

            // Back on the UI thread: RefreshDevices touches the window.
            Dispatcher.BeginInvoke(() =>
            {
                if (_allowExit || generation != _enumerationGeneration || _deviceRemoved != removed
                    || automatic != _settings.AutomaticTouchpad) return;
                if (!removed && _receiver?.FirstContactReport != null)
                {
                    _refreshWhenIdle = true;
                    return;
                }
                AppLog.Write("touchpad topology changed: refreshing devices");
                _deviceRecoveryAttempts = 0;
                RefreshDevices();
            });
        });
    }

    private volatile GameDisplay? _gameDisplay;
    private GameDisplay? _lastGameDisplay;

    private void FollowGameDisplay(bool active)
    {
        if (!active || _settings.OutputMonitorMode != "game")
        {
            _gameDisplay = null;
            return;
        }
        if (_foregroundApplication is not { } game)
            return;
        var current = MonitorTargets.ForWindow(ForegroundApplicationDetector.WindowFor(game.ProcessId));
        _gameDisplay = current;
        if (current is not null) _lastGameDisplay = current;
    }

    private readonly SemaphoreSlim _editionReaders = new(2);
    private long _editionDeadline;
    private readonly OsuEditions _editions = new();
    private readonly HashSet<string> _editionProbes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, uint> _editionProcesses = new(StringComparer.OrdinalIgnoreCase);

    private async Task InspectEditionAsync(string path, uint pid = 0)
    {
        if (!OsuEditions.CanInspect(path) || (_editionProcesses.TryGetValue(path, out var seen)
            && (pid == 0 || seen == pid)) || !_editionProbes.Add(path)) return;
        try
        {
            // Yield even for cached files so the foreground and settings change finishes first.
            await Task.Yield();
            await _editionReaders.WaitAsync();
            bool? edition;
            try { edition = await Task.Run(() => OsuEditions.Inspect(path)); }
            finally { _editionReaders.Release(); }
            if (_allowExit) return;
            // A temporarily unreadable executable must be retried when the same game regains focus.
            if (!edition.HasValue) _editionProcesses.Remove(path);
            else if (pid != 0) _editionProcesses[path] = pid;
            bool active = string.Equals(_foregroundApplication?.ExecutablePath, path, StringComparison.OrdinalIgnoreCase);
            var changed = _editions.Find(path) != edition;
            if (changed)
            {
                _editions.Remember(path, edition);
                _routing = null;
            }
            if (active)
            {
                _editionDeadline = 0;
                // A foreground event may still be queued behind the file read.
                ActivationTimer_Tick(this, EventArgs.Empty);
            }
            if (!changed) return;
            if (GameSelector.IsLoaded) SyncGameOutput();
            UpdateLiveHint();
            UpdateChecklist(force: true);
        }
        catch (Exception ex)
        {
            AppLog.Write("edition detection: " + LogSafeException.Describe(ex));
        }
        finally { _editionProbes.Remove(path); }
    }

    private bool _estellaTablet;
    private long _estellaDeadline;

    private async Task RefreshEstellaAsync()
    {
        if (_estellaDeadline != 0) return;
        _estellaDeadline = MonotonicClock.Deadline(250);
        try
        {
            await Task.Yield();
            var enabled = await Task.Run(() =>
            {
                var root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                return root.Length == 0 ? null : EstellaSettings.ReadTabletMode(Path.Combine(root, "estella", "settings.cfg"));
            });
            if (_allowExit || !enabled.HasValue || _estellaTablet == enabled.Value) return;
            _estellaTablet = enabled.Value;
            _routing = null;
            if (GameSelector.IsLoaded) SyncGameOutput();
            UpdateLiveHint();
            UpdateChecklist(force: true);
        }
        catch (Exception ex) { AppLog.Write("Estella settings: " + LogSafeException.Describe(ex)); }
        finally
        {
            _estellaDeadline = 0;
            if (!_allowExit && string.Equals(_foregroundApplication?.ProcessName, "estella", StringComparison.OrdinalIgnoreCase))
                ActivationTimer_Tick(this, EventArgs.Empty);
        }
    }

    private GameRouting? _routing;
    private GameRouting Routing => _routing ??= new(_settings.WhitelistApplications, _settings.BlacklistApplications,
        _settings.GameOutputs, _editions, _estellaTablet);
    private GameRouting.Decision ForegroundRoute => Routing.Resolve(_settings.ActivationMode,
        _foregroundApplication?.ProcessName, _foregroundApplication?.ExecutablePath, _foregroundIsSelf);

    private bool GameNeedsPen() => RecommendedSettings.NeedsVirtualPen(
        _foregroundApplication?.ProcessName, _foregroundApplication?.ExecutablePath, _settings.GameOutputs, _editions, _estellaTablet);

    private void EvaluateActivationState()
    {
        var foreground = ForegroundRoute;
        var shouldBeActive = !_sessionSuspended && foreground.Active;

        // Avoid starting the wrong driver on the first tick of a portable install.
        // A slow metadata read must never prevent activation beyond one watchdog interval.
        bool awaitingEdition = shouldBeActive && _settings.AutomaticGameOutput
            && _editionDeadline != 0 && !MonotonicClock.IsDue(_editionDeadline)
            && _foregroundApplication?.ExecutablePath is { } path && _editionProbes.Contains(path);
        bool awaitingEstella = _estellaDeadline != 0 && shouldBeActive && _settings.AutomaticGameOutput
            && foreground.Game == "estella" && foreground.Override == null && !MonotonicClock.IsDue(_estellaDeadline);
        var transition = ActivationPolicy.Next(shouldBeActive, _serviceActive, awaitingEdition || awaitingEstella,
            _pendingDeactivationMs != 0, MonotonicClock.IsDue(_pendingDeactivationMs));
        if (transition == ActivationPolicy.Transition.Wait)
        {
            UpdateActivationStatus();
            return;
        }

        // Reattaching the virtual tablet can take seconds. Keep the connection briefly
        // while releasing the pen immediately, even on a direct game-to-game switch.
        if (transition == ActivationPolicy.Transition.Release)
        {
            Volatile.Write(ref _pendingDeactivationMs, MonotonicClock.Deadline(DeactivationGrace.TotalMilliseconds));
            ReleasePenNow();
            _mouseGate?.ReleasePen();
            // Snapshot before UpdateActivationStatus unregisters the shortcut and
            // FollowGameDisplay clears the game monitor. Ignore input during the grace period.
            if (!_testListening && !_sessionSuspended)
                _recentCapture = (Environment.TickCount64, SelectedDevice, BuildLiveFacts(), VirtualTabletBackend.DriverUnresponsive);
            AppLog.Write($"activation: waiting {DeactivationGrace.TotalMilliseconds:F0}ms before stopping, "
                + "so a quick switch back does not re-attach the tablet");
            UpdateActivationStatus();
            return;
        }

        FollowGameDisplay(shouldBeActive);
        var game = shouldBeActive ? foreground.Game : "";
        if (shouldBeActive)
            _activeOverride = foreground.Override != null;
        var gameUsesPen = shouldBeActive && _settings.AutomaticGameOutput && foreground.UsesPen;
        var routeChanged = gameUsesPen != _gameUsesPen;
        if (shouldBeActive && _serviceActive && !routeChanged &&
            (_activeGame != game || _activeGamePid != _foregroundApplication?.ProcessId))
        {
            // Keep the driver connected. Only diagnostics start over for the new game.
            _gameBaseline = CaptureTotals();
            _activeGame = game;
        }
        if (shouldBeActive) _activeGamePid = _foregroundApplication?.ProcessId;
        if (routeChanged && shouldBeActive && _serviceActive)
            StopCapture();

        // Reopen the output gate only after the new display and driver are selected.
        if (shouldBeActive && !routeChanged && _pendingDeactivationMs != 0)
        {
            _recentCapture = null;
            Volatile.Write(ref _pendingDeactivationMs, 0);
        }

        if (shouldBeActive != _serviceActive || routeChanged)
        {
            if (shouldBeActive)
                _activationRequestedAtUtc = DateTimeOffset.UtcNow;
            else
                _deactivationRequestedAtUtc = DateTimeOffset.UtcNow;

            if (shouldBeActive)
                _recentCapture = null;
            if (shouldBeActive && _effectiveBackendOverride != null)
            {
                _effectiveBackendOverride = null;
                NotifyBackendOverrideChanged();
            }
            _activeGame = game;
            _gameUsesPen = gameUsesPen;
            if (routeChanged)
            {
                _effectiveBackendOverride = null;
                NotifyBackendOverrideChanged();
                AppLog.Write($"game output: {PreferredBackend}");
            }
            if (shouldBeActive)
            {
                _vmultiReconnectRequired = false;
                _vmultiAutoRetries = 0;
            }
            _serviceActive = shouldBeActive;
            Volatile.Write(ref _pendingDeactivationMs, 0);
            // The interface says "whitelist miss: <program>", but that sentence never reached the log - and
            // "why is it not capturing?" is the most common question a log has to answer.
            AppLog.Write($"activation: -> {(shouldBeActive ? "active" : "inactive")} "
                + $"mode={ActivationPolicy.Normalize(_settings.ActivationMode)} "
                + $"fg={(string.IsNullOrEmpty(_foregroundApplication?.ProcessName) ? "(unknown)" : _foregroundApplication.ProcessName)} "
                + $"self={(_foregroundIsSelf ? 1 : 0)} suspended={(_sessionSuspended ? 1 : 0)} "
                + $"whitelist={_settings.WhitelistApplications.Count} reason={DescribeActivationReason()}");


            _receiverStartFailed = false;
            _receiverRetryAfterMs = 0;
            _lastReceiverError = null;
            _tabletRetryAtMs = 0;
            _tabletRetryAttempts = 0;
            _outputFault = OutputFault.None;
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
            {
                // Leaving the game while a listen-only test was running left the button saying "stop the test" and the
                // capture never coming back: stopping the session does not clear that flag on its own.
                if (_testListening)
                {
                    _testListening = false;
                    UpdateTouchTestButton();
                }

                StopCapture();
            }
        }
        else if ((_serviceActive || _testListening) && _receiver is null
                 && (_receiverRetryAfterMs == 0 || MonotonicClock.IsDue(_receiverRetryAfterMs)))
        {
            // A retry is a retry of what the player configured. Leaving the fallback latch in place made the timer
            // restart the virtual pen instead, and the tablet was never asked again.
            if (_effectiveBackendOverride is not null && !_vmultiReconnectRequired)
            {
                _effectiveBackendOverride = null;
                AppLog.Write("retry: clearing the temporary backend fallback so the configured one is tried again");
                NotifyBackendOverrideChanged();
            }

            StartBackgroundCapture();
        }

        UpdateActivationStatus();
    }

    // The activation timer runs even when a failed open stopped the receiver and its statistics timer.
    private void RecoverOutputIfDue()
    {
        if (!CanPublish || _deviceRemoved || _tabletStartInFlight || _preparingPen || _preparingTablet) return;
        if (CheckTabletAttachment() || (_tabletRetryAtMs == 0 && _penProbeAtMs == 0)) return;

        var recovery = OutputRecovery.Choose(CanPublish, _vmultiOutput != null || _tablet is { IsRunning: true },
            PreferredBackend == "tablet", MonotonicClock.IsDue(_tabletRetryAtMs),
            MonotonicClock.IsDue(_penProbeAtMs), _diagnoseUntil != null);
        if (recovery == RecoveryStep.RetryTablet)
        {
            _tabletRetryAtMs = 0;
            _vmultiReconnectRequired = false;
            _receiverRetryAfterMs = 0;
            AppLog.Write("no working output; retrying the virtual tablet backend");
            if (_receiver != null) StopCapture();
            _effectiveBackendOverride = null;
            NotifyBackendOverrideChanged();
            StartBackgroundCapture();
            UpdateActivationStatus();
            return;
        }
        if (recovery == RecoveryStep.ProbePen)
        {
            _penProbeAtMs = MonotonicClock.Deadline(15_000);
            RefreshVMultiStatus(recover: true);
        }
    }

    private void UpdateActivationStatus()
    {
        // The watchdog calls this four times a second. Re-rendering identical text on every tick was
        // allocating a few strings and WPF property updates each time (about 2.7k objects per 12 minutes in
        // a heap that never needed to collect), so skip the work when nothing it shows has changed.
        var outputKind = _tablet is { IsRunning: true } ? 2 : _vmultiOutput is not null ? 1 : 0;
        UpdatePauseShortcut();
        var current = (
            _serviceActive,
            TouchpadControl.Enabled,
            outputKind,
            _settings.ActivationMode ?? string.Empty,
            _foregroundApplication?.ProcessId ?? 0,
            _deviceRemoved,
            // A temporary fallback changes what the header should say, so it has to be part of the change check;
            // without it the header kept claiming the configured backend after a fallback.
            _effectiveBackendOverride ?? string.Empty, _pauseShortcut, _pauseShortcutError, Routing);

        // Putting the device into the snapshot removed the old "&& SelectedDevice is not null" guard:
        // on a machine with no pad recognised that guard disabled the short circuit for good and the window
        // rendered the whole page four times a second for as long as it was open.
        _mouseGate?.SetEnabled(CanPublish && _receiver is not null && outputKind != 0
            && (_settings.SuppressNativeMouseMove || outputKind == 2));
        if (current == _renderedStatus && _renderedDeviceName == (SelectedDevice?.Name ?? string.Empty))
            return;

        _renderedStatus = current;
        _renderedDeviceName = SelectedDevice?.Name ?? string.Empty;
        // The filter is the only thing that stops the touchpad's own relative movement from
        // fighting the absolute pen, so it must be live exactly while this software is working.
        var mode = ActivationPolicy.Normalize(_settings.ActivationMode) switch
        {
            ActivationPolicy.AlwaysOn => L10n.T("总是开启"),
            ActivationPolicy.Whitelist => L10n.T("程序白名单"),
            ActivationPolicy.Blacklist => L10n.T("程序黑名单"),
            _ => L10n.T("总是关闭")
        };

        CurrentForegroundText.Text = _foregroundIsSelf
            ? _lastExternalForegroundApplication is null
                ? L10n.T("Touchpad 2 Tablet 设置窗口（当前不匹配任何应用规则）")
                : L10n.F($"Touchpad 2 Tablet 设置窗口 · 上一个程序：{_lastExternalForegroundApplication.DisplayName}")
            : _foregroundApplication is null
                ? (_foregroundIsSelf ? L10n.T("Touchpad 2 Tablet 窗口（按设计不采集）") : L10n.T("未识别到前台程序"))
                : $"{_foregroundApplication.DisplayName} · {_foregroundApplication.ExecutablePath ?? L10n.T("路径不可读")}";

        var mappingPaused = !TouchpadControl.Enabled;
        ResumeModeButton.Visibility = mappingPaused ? Visibility.Visible : Visibility.Collapsed;
        ResumeModeButton.Content = L10n.F($"恢复{mode}");
        var hasOutput = _tablet is { IsRunning: true } || _vmultiOutput is not null;
        var waiting = !_serviceActive && _settings.ActivationMode == ActivationPolicy.Whitelist
            && _settings.WhitelistApplications.Count > 0 && !_sessionSuspended && !_deviceRemoved && SelectedDevice != null;
        StatusBadge.Text = mappingPaused ? L10n.T("临时关闭")
            : waiting ? L10n.T("等待游戏") : !_serviceActive ? L10n.T("已暂停")
            : hasOutput ? L10n.T("工作中") : L10n.T("仅预览");
        StatusDot.Fill = _serviceActive && !mappingPaused && hasOutput ? OkDotBrush : PauseDotBrush;
        HeaderReasonText.Text = mappingPaused ? L10n.T("恢复后沿用上次的模式") : waiting
            ? L10n.T("仅在名单中的游戏里启用") : DescribeActivationReason();
        UpdateTrayPauseItem();
        UpdateTrayTooltip();
        ExpireFooterStatus();

        ActivationModeSummary.Text = mappingPaused ? L10n.T("已临时关闭") : L10n.F($"当前模式：{mode}");
        ActivationStateText.Text = mappingPaused ? "" : !_serviceActive
            ? (_foregroundIsSelf
                ? L10n.T("设置窗口中暂停采集")
                : L10n.T("等待游戏进入前台"))
            : TouchpadControl.Enabled ? L10n.T("当前状态：允许工作") : L10n.T("当前状态：紧急暂停");
        ActivationStateText.Foreground = _serviceActive ? OkTextBrush : PauseTextBrush;

        if (mappingPaused)
            ServiceStatusText.Text = L10n.F($"已临时关闭。恢复后将继续使用{mode}。");
        else if (!_serviceActive)
        {
            ServiceStatusText.Text = IdleServiceHint();
        }
        else if (SelectedDevice is null)
            ServiceStatusText.Text = L10n.T("当前模式允许工作，但尚未选择可用的触摸板。");
        else if (_receiver is not null && (_tablet is { IsRunning: true } || _vmultiOutput is not null))
            ServiceStatusText.Text = (_tablet is { IsRunning: true } ? L10n.T("虚拟数位板已连上：") : L10n.T("虚拟笔输出已连接："))
                + (_settings.TipDownOnContact
                    ? L10n.T("单指触摸=笔尖按下，离开或多指=抬笔。")
                    : L10n.T("单指移动=笔尖位置，不按笔尖（仅移动）；需要点击请用键盘或打开“单指接触时按下笔尖”。"));
        else if (_receiver is not null)
            ServiceStatusText.Text = L10n.T("后台监听已启动，但未连接兼容 VMulti；当前仅预览，不输出笔输入。");
        else if (_receiverStartFailed)
            ServiceStatusText.Text = L10n.T("后台输入监听启动失败；请刷新设备或检查兼容性。");
        else
            ServiceStatusText.Text = L10n.T("正在启动后台输入监听…");
    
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

    /// <summary>The working timing in the player's words, for sentences that have to name it.</summary>
    private string DescribeActivationMode()
    {
        var mode = ActivationPolicy.Normalize(_settings.ActivationMode);
        if (string.Equals(mode, ActivationPolicy.AlwaysOff, StringComparison.OrdinalIgnoreCase))
            return L10n.T("总是关闭");
        if (string.Equals(mode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase))
            return L10n.T("总是开启");
        if (string.Equals(mode, ActivationPolicy.Blacklist, StringComparison.OrdinalIgnoreCase))
            return L10n.T("程序黑名单");
        return L10n.T("程序白名单");
    }

    private string DescribeActivationReason()
    {
        var mode = _settings.ActivationMode;
        if (string.Equals(mode, ActivationPolicy.AlwaysOff, StringComparison.OrdinalIgnoreCase))
            return L10n.T("运行模式：总是关闭");

        if (string.Equals(mode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase))
            return _serviceActive ? L10n.T("运行模式：总是开启") : L10n.T("运行模式：总是开启 · 服务未就绪");

        var whitelist = string.Equals(mode, ActivationPolicy.Whitelist, StringComparison.OrdinalIgnoreCase);
        if (_foregroundIsSelf)
            return whitelist ? L10n.T("设置窗口在前台 · 白名单模式暂停") : L10n.T("设置窗口在前台 · 黑名单模式暂停");

        var name = _foregroundApplication?.DisplayName;
        if (string.IsNullOrEmpty(name))
        {
            // Distinguish this window from an unknown foreground process.
            if (_foregroundIsSelf)
                return whitelist ? L10n.T("白名单模式 · Touchpad 2 Tablet 窗口在前台") : L10n.T("黑名单模式 · Touchpad 2 Tablet 窗口在前台");

            return whitelist ? L10n.T("白名单模式 · 未识别前台程序") : L10n.T("黑名单模式 · 未识别前台程序");
        }

        return whitelist
            ? (_serviceActive ? L10n.F($"白名单命中：{name}") : L10n.F($"白名单未命中：{name}"))
            : (_serviceActive ? L10n.F($"黑名单未命中：{name}") : L10n.F($"黑名单命中：{name}"));
    }

    /// <summary>
    /// The four mode cards replace the old combo box. Listening to Checked (not Click) keeps the
    /// keyboard and assistive-technology paths equivalent; the guard makes the sync below a no-op,
    /// so setting the selection programmatically can never re-enter this handler.
    /// </summary>
    private void ActivationModeOption_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || _syncingMode || sender is not RadioButton { Tag: string mode })
            return;

        if (string.Equals(DisplayMode, mode, StringComparison.OrdinalIgnoreCase))
            return;

        SetActivationMode(mode);
        UpdateBackendDetail();
    }

    private void SyncActivationModeOptions()
    {
        _syncingMode = true;
        var mode = DisplayMode;
        ModeAlwaysOn.IsChecked = string.Equals(mode, ActivationPolicy.AlwaysOn, StringComparison.OrdinalIgnoreCase);
        ModeWhitelist.IsChecked = string.Equals(mode, ActivationPolicy.Whitelist, StringComparison.OrdinalIgnoreCase);
        ModeBlacklist.IsChecked = string.Equals(mode, ActivationPolicy.Blacklist, StringComparison.OrdinalIgnoreCase);
        ModeAlwaysOff.IsChecked = string.Equals(mode, ActivationPolicy.AlwaysOff, StringComparison.OrdinalIgnoreCase);
        _syncingMode = false;
    }

    private void SetActivationMode(string mode)
    {
        if (!new[] { ActivationPolicy.AlwaysOn, ActivationPolicy.Whitelist, ActivationPolicy.Blacklist, ActivationPolicy.AlwaysOff }
            .Contains(mode, StringComparer.OrdinalIgnoreCase))
            return;

        _settings.ActivationMode = mode;
        if (!TouchpadControl.Enabled) ToggleEmergencyPause();
        AppLog.Write("activation mode: " + ActivationPolicy.Normalize(mode));
        SyncActivationModeOptions();
        SaveSettings();
        UpdateTrayModeChecks();
        EvaluateActivationState();
    }

    private void UpdateApplicationLists()
    {
        _routing = null;
        foreach (var entry in _settings.WhitelistApplications) _ = InspectEditionAsync(entry.Trim());
        WhitelistListBox.ItemsSource = null;
        WhitelistListBox.ItemsSource = _settings.WhitelistApplications;
        if (GameSelector.IsLoaded) Games_Loaded(this, new RoutedEventArgs());
        BlacklistListBox.ItemsSource = null;
        BlacklistListBox.ItemsSource = _settings.BlacklistApplications;
        UpdateRemoveButtons();
    }

    /// <summary>
    /// The remove buttons used to do nothing when nothing was selected - a click with no answer at all.
    /// They are disabled instead, so "there is nothing to remove" is visible before the click.
    /// </summary>
    private void ApplicationList_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UpdateRemoveButtons();

    private void UpdateRemoveButtons()
    {
        if (RemoveWhitelistButton is not null)
            RemoveWhitelistButton.IsEnabled = WhitelistListBox?.SelectedItem is string;
        if (RemoveBlacklistButton is not null)
            RemoveBlacklistButton.IsEnabled = BlacklistListBox?.SelectedItem is string;
    }

    private void AddForegroundToWhitelist_Click(object sender, RoutedEventArgs e) =>
        AddForegroundApplication(_settings.WhitelistApplications);

    private void AddForegroundToBlacklist_Click(object sender, RoutedEventArgs e) =>
        AddForegroundApplication(_settings.BlacklistApplications);

    private void AddForegroundApplication(List<string> target)
    {
        if (_lastExternalForegroundApplication is null)
        {
            FooterStatus.Text = L10n.T("尚未识别上一个前台程序。请先打开目标程序，再切回 Touchpad2Tablet。");
            return;
        }

        var executable = _lastExternalForegroundApplication.ExecutablePath;
        var entry = string.IsNullOrWhiteSpace(executable)
            ? _lastExternalForegroundApplication.ProcessName + ".exe"
            : executable;

        AppLog.Write($"rule list: adding {(ReferenceEquals(target, _settings.WhitelistApplications) ? "whitelist" : "blacklist")} entry");
        AddApplications(target, [entry]);
    }

    private void BrowseWhitelist_Click(object sender, RoutedEventArgs e) =>
        BrowseApplications(_settings.WhitelistApplications);

    private void BrowseBlacklist_Click(object sender, RoutedEventArgs e) =>
        BrowseApplications(_settings.BlacklistApplications);

    private void BrowseApplications(List<string> target)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = L10n.T("选择要加入规则的程序"),
            Filter = L10n.T("Windows 程序 (*.exe)|*.exe"),
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog(this) != true)
            return;

        AddApplications(target, dialog.FileNames);
    }

    private void AddApplications(List<string> target, IReadOnlyList<string> entries)
    {
        var (added, duplicates, overflow) = ActivationPolicy.AddEntries(target, entries);
        if (added > 0)
        {
            SaveSettings();
            UpdateApplicationLists();
            EvaluateActivationState();
            if (ReferenceEquals(target, _settings.WhitelistApplications))
                GameSelector.SelectedValue = RecommendedSettings.ProfileKey(target[^1]);
        }

        FooterStatus.Text = entries.Count == 1 && overflow == 0
            ? added == 0 ? L10n.T("该程序已经在列表中。") : L10n.F($"已添加程序：{Path.GetFileName(target[^1])}")
            : L10n.F($"已添加 {added} 个程序。") + (duplicates > 0 ? L10n.F($"跳过 {duplicates} 个重复项。") : "")
                + (overflow > 0 ? L10n.F($"列表已满，另有 {overflow} 个未添加。") : "");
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

    private static string DeviceLabel(TouchpadDevice device) => device.Connection switch
    {
        TouchpadConnection.I2C => L10n.T("内置触摸板"),
        TouchpadConnection.Receiver => L10n.T("USB 接收器接口"),
        TouchpadConnection.Usb => L10n.T("USB 触摸板"),
        TouchpadConnection.Bluetooth => L10n.T("蓝牙触摸板"),
        _ => device.Name
    };

    private void RefreshDevices_Click(object sender, RoutedEventArgs e) => RefreshDevices();

    private void RefreshDevices()
    {
        _enumerationGeneration++;
        _refreshWhenIdle = false;
        StopCapture();
        _receiverStartFailed = false;
        _deviceRemoved = false;
        // A manual refresh is the user's way of saying "try again now".
        if (_receiverRetryAfterMs != 0)
            _receiverRetryAfterMs = 0;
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
            foreach (var candidate in _devices)
                candidate.DescriptorStatus = DescriptorCheck.Run(candidate);
            _lastPublished.Reset();
        }
        catch (Exception ex)
        {
            FooterStatus.Text = L10n.T("设备枚举失败：") + ex.Message;
        }

        _devicesEnumerated = true;

        // A refresh may be exactly when the touchpad finally shows up.
        UpdateFirstRunNote();

        _loading = true;
        DeviceCombo.ItemsSource = _devices.Select(device =>
        {
            var size = device.Width.HasValue && device.Height.HasValue
                ? $"{device.Width.Value:F0} × {device.Height.Value:F0} mm"
                : L10n.T("尺寸未知");
            return device.Connection == TouchpadConnection.Receiver
                ? L10n.F($"USB 接收器接口 [{device.Vendor:X4}:{device.Product:X4}]")
                : $"{DeviceLabel(device)} · {size} [{device.Vendor:X4}:{device.Product:X4}]";
        }).ToArray();

        var selectedIndex = TouchpadSelection.Choose(_devices, oldPath, oldSignature, _settings.AutomaticTouchpad);
        DeviceCombo.SelectedIndex = selectedIndex;
        _loading = false;

        // The device interface path is a stable machine fingerprint (and can carry a serial number), which the
        // report has promised never to include. The log says the same thing without the path itself.
        AppLog.Write($"devices: found={_devices.Count} selectedIndex={DeviceCombo.SelectedIndex} "
            + $"savedPathSelected={!string.IsNullOrEmpty(_settings.SelectedDevicePath)}");

        if (SelectedDevice is { } selected)
        {
            _settings.SelectedDevicePath = selected.Path;
            _settings.SelectedDeviceSignature = selected.Signature;
            FooterStatus.Text = L10n.F($"已识别输入接口：{DeviceLabel(selected)}。");
            AppLog.Write($"devices: using '{selected.Name}' {selected.Vendor:X4}:{selected.Product:X4}");
        }
        else if (_devices.Count == 0)
        {
            FooterStatus.Text = L10n.T("未发现可读取的 Windows Precision Touchpad。可以生成诊断报告帮助定位问题。");
        }
        else
        {
            FooterStatus.Text = L10n.F($"发现 {_devices.Count} 个输入接口，请选择要使用的设备。");
        }

        TouchpadHint.Text = _devices.Any(d => d.Connection == TouchpadConnection.Receiver)
            ? L10n.T("接收器也会显示输入接口，不代表多了一块触摸板。自动模式按实际触点选择，手动选择可固定设备。")
            : L10n.T("每次开始定位时，以第一块收到触点的触摸板为准。手动选择可固定设备。");
        _selectedDevicePath = SelectedDevice?.Path;
        if (IsLoaded && _preparePenOnLaunch && SelectedDevice is not null)
            RefreshVMultiStatus();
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
            + $"driver={(VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive ? "missing" : "present")} "
            + $"selected={(SelectedDevice is { } picked ? $"{picked.Vendor:X4}:{picked.Product:X4}" : "none")}");
    }

    private void AutoTouchpad_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading || _settings.AutomaticTouchpad == (AutoTouchpadCheck.IsChecked == true)) return;
        _settings.AutomaticTouchpad = AutoTouchpadCheck.IsChecked == true;
        if (_deviceRemoved)
        {
            // RefreshDevices clears the removal flag and can adopt a receiver-only
            // interface. Let the recovery probe check eligibility before refreshing.
            _refreshWhenIdle = false;
            _deviceRecoveryAfterUtc = DateTime.MinValue;
            SaveSettings();
            return;
        }
        if (_settings.AutomaticTouchpad)
        {
            // Fixed mode ignores arrivals. Include devices attached since the last scan.
            RefreshDevices();
            return;
        }
        _refreshWhenIdle = false;
        SaveSettings();
        if (_receiver != null)
        {
            StopCapture();
            EvaluateActivationState();
        }
    }

    private void RememberActivePad(TouchpadDevice pad, int generation)
    {
        if (generation != Volatile.Read(ref _frameGeneration) || !_settings.AutomaticTouchpad
            || _receiver?.ActiveDevice != pad) return;
        int index = _devices.IndexOf(pad);
        if (index < 0) return;
        _loading = true;
        try { DeviceCombo.SelectedIndex = index; }
        finally { _loading = false; }
        _settings.SelectedDevicePath = pad.Path;
        _settings.SelectedDeviceSignature = pad.Signature;
        _selectedDevicePath = pad.Path;
        SaveSettings();
        UpdateDeviceSummary();
        UpdateStatusBadge();
        AppLog.Write($"devices: selected from contact {pad.Vendor:X4}:{pad.Product:X4}");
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
            _selectedDevicePath = selected.Path;
            _deviceRemoved = false;
            _settings.AutomaticTouchpad = false;
            AutoTouchpadCheck.IsChecked = false;
            if (_preparePenOnLaunch && IsLoaded)
                RefreshVMultiStatus();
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
                ? L10n.T("未发现兼容的 Precision Touchpad。设备可能使用了非标准 HID 描述符，或 Windows 未将其暴露为 Raw Input 触摸板。")
                : L10n.F($"发现 {_devices.Count} 个设备，但尚未选择。");
            return;
        }

        var width = device.Width.HasValue ? $"{device.Width.Value:F1} mm" : L10n.T("未知");
        var height = device.Height.HasValue ? $"{device.Height.Value:F1} mm" : L10n.T("未知");
        DeviceSummary.Text =
            $"{DeviceLabel(device)}\nVID/PID：{device.Vendor:X4}:{device.Product:X4}\n"
            + (device.Connection == TouchpadConnection.Receiver ? L10n.T("接收器声明的接口，不代表连接了另一块实体触摸板。\n") : L10n.F($"物理尺寸：{width} × {height}\n"))
            + L10n.F($"输入报告长度：{device.InputLength} bytes · 坐标轴：{device.Axes.Count}")
            + (device.DescriptorStatus == "ok" ? L10n.T("\n坐标解码自检通过") : "");
    }

    private void UpdateStatusBadge()
    {
        HeaderDeviceText.Text = SelectedDevice is { } device ? DeviceLabel(device)
            : (_devices.Count == 0 ? L10n.T("未发现触摸板") : L10n.T("未选择设备"));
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

        var areaText = L10n.F($"保留 {width * 100:F0}% × {height * 100:F0}%，起点 {left * 100:F0}% / {top * 100:F0}%");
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

        var parts = new List<string> { SelectedDevice is { } pad ? DeviceLabel(pad) : L10n.T("触摸板") };
        if (invertX || invertY)
        {
            var axes = invertX && invertY ? L10n.T("X 与 Y") : invertX ? "X" : "Y";
            parts.Add(L10n.F($"反转 {axes} 轴"));
        }

        if (Math.Abs(rotation) >= 0.01)
            parts.Add(L10n.F($"旋转 {rotation:F0}°"));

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
                    : L10n.T("尺寸未知 · 按 16:9 显示");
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

    private void AlignFill_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(null, L10n.T("已对齐：铺满整块触摸板"));

    private void Align16By9_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(16d / 9d, L10n.T("已对齐：16:9（居中）"));

    private void Align4By3_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(4d / 3d, L10n.T("已对齐：4:3（居中）"));

    private void Align1By1_Click(object sender, RoutedEventArgs e) => ApplyAspectPreset(1d, L10n.T("已对齐：1:1（居中）"));

    private void AlignGame_Click(object sender, RoutedEventArgs e)
    {
        // The display the pen is mapped to is the one whose shape the aim should match.
        var (_, _, width, height) = MonitorTargets.Resolve(
            _settings.OutputMonitorMode, _displayPlan.Index, MonitorLists());
        if (_settings.OutputMonitorMode == "game")
        {
            if (_lastGameDisplay is not { } screen)
            {
                FooterStatus.Text = L10n.T("请先切到游戏一次，以便识别游戏所在的显示器。");
                return;
            }
            width = (int)Math.Round(width * screen.Width);
            height = (int)Math.Round(height * screen.Height);
        }
        ApplyAspectPreset(height > 0 ? width / (double)height : 16d / 9d,
            L10n.F($"已对齐：当前输出显示器的宽高比（{width}×{height}）"));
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
        FooterStatus.Text = L10n.T("已恢复完整触摸板区域。");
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
            BackendWarningText.Text = L10n.T("当前是“虚拟数位板 + 总是开启”：整个桌面由虚拟笔驱动，触摸板会被当成数位板，")
                + L10n.T("菜单里移动就会拖拽。日常使用请把运行模式改成“程序白名单”。");
        }

        // The header must describe what is actually in use, not what the profile asks for: after a temporary
        // fallback those differ, and silently showing the configured backend reads as "it is working".
        HeaderBackendText.Text = _settings.AutomaticGameOutput && !_serviceActive ? L10n.T("自动跟随游戏") : _gameUsesPen ? L10n.T("虚拟笔（自动）") : _effectiveBackendOverride is not null
            ? L10n.T("虚拟笔（数位板暂不可用）")
            : string.Equals(EffectiveBackend, "tablet", StringComparison.OrdinalIgnoreCase)
                ? L10n.T("虚拟数位板")
                : L10n.T("VMulti 虚拟笔");

        if (_settings.AutomaticGameOutput)
        {
            BackendDetailText.Text = L10n.T("osu! lazer 和已开启内置数位板的 Estella 自动使用虚拟数位板，其他游戏默认使用虚拟笔。");
            return;
        }

        if (!string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase))
        {
            BackendDetailText.Text = L10n.T("当前使用 VMulti 虚拟笔：所有游戏都能收到绝对坐标笔输入，延迟最低；")
                + L10n.T("lazer 的 Tablet 设置不会出现（它靠内置 OpenTabletDriver 识别设备）。");
            return;
        }

        BackendDetailText.Text = VirtualTabletBackend.ClientInstalled && !VirtualTabletBackend.DriverUnresponsive
            ? L10n.T("虚拟数位板：激活时会临时连上一块 8 字节报告的虚拟笔数位板，lazer 可识别并按你的区域/旋转设置工作；")
              + L10n.T("停止工作时立即断开，桌面不受影响。")
            : L10n.T("虚拟数位板驱动未安装或无响应，请在首页准备驱动。");
    }

    /// <summary>Fills the "output range" picker with the desktop and every connected display.</summary>
    private void RefreshMonitorChoices()
    {
        var loading = _loading;
        _loading = true;
        try { RebuildDisplayPlan(); PopulateMonitorChoices(); }
        finally { _loading = loading; }
    }

    private void PopulateMonitorChoices()
    {
        if (MonitorCombo is null)
            return;

        var monitors = MonitorLists();
        MonitorCombo.Items.Clear();
        MonitorCombo.Items.Add(new ComboBoxItem { Content = L10n.T("跟随游戏所在屏幕（推荐）"), Tag = "game" });
        MonitorCombo.Items.Add(new ComboBoxItem { Content = L10n.T("整个虚拟桌面（多屏时横跨全部）"), Tag = "all" });

        var primary = monitors.FirstOrDefault(m => m.IsPrimary);
        if (primary.Width > 0)
            MonitorCombo.Items.Add(new ComboBoxItem { Content = L10n.F($"仅主显示器（{primary.Width} × {primary.Height}）"), Tag = "primary" });

        for (var i = 0; i < monitors.Count; i++)
        {
            var monitor = monitors[i];
            MonitorCombo.Items.Add(new ComboBoxItem
            {
                Content = L10n.T("仅 ") + monitor.Name,
                Tag = $"index:{i}"
            });
        }

        var wanted = _settings.OutputMonitorMode switch
        {
            "game" => "game",
            "primary" => "primary",
            "index" => $"index:{_displayPlan.Index}",
            _ => "all"
        };

        MonitorCombo.SelectedValue = wanted;
        if (MonitorCombo.SelectedIndex < 0)
            MonitorCombo.SelectedIndex = 0;

        UpdateMonitorHint();
    }

    private void UpdateMonitorHint()
    {
        if (MonitorDetailText is null) return;
        MonitorDetailText.Text = _displayPlan.Missing
            ? L10n.T("暂时无法确认原显示器，正在使用上方屏幕。识别到原屏幕后会自动恢复。")
            : _settings.OutputMonitorMode switch
            {
                "game" => L10n.T("虚拟笔自动跟随游戏窗口。把游戏移到另一块屏幕，定位范围也会跟着移动。"),
                "all" when MonitorLists().Count > 1 => L10n.T("虚拟笔跨屏定位。并排屏幕按缩放分配宽度，上下排列则分配高度。"),
                "all" => L10n.T("当前只有一块显示器。接入其他屏幕后，虚拟笔会覆盖整个桌面。"),
                _ => L10n.T("虚拟笔固定在所选屏幕。要跟随游戏窗口，请选择「跟随游戏所在屏幕」。")
            };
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

            // Remember the display itself: the number is renumbered whenever a monitor is unplugged or the primary
            // changes, and a saved profile used to follow the number to whatever screen took its place.
            var monitors = MonitorLists();
            _settings.OutputMonitorKey = _settings.OutputMonitorIndex >= 0 && _settings.OutputMonitorIndex < monitors.Count
                ? monitors[_settings.OutputMonitorIndex].Key : string.Empty;
            _settings.OutputMonitorIdentity = _settings.OutputMonitorIndex >= 0
                                             && _settings.OutputMonitorIndex < monitors.Count
                ? Touchpad2Tablet.Core.Mapping.MonitorIdentity.For(
                    monitors[_settings.OutputMonitorIndex].X,
                    monitors[_settings.OutputMonitorIndex].Y,
                    monitors[_settings.OutputMonitorIndex].Width,
                    monitors[_settings.OutputMonitorIndex].Height)
                : string.Empty;
        }
        else
        {
            _settings.OutputMonitorMode = tag;
            _settings.OutputMonitorIndex = 0;
            _settings.OutputMonitorIdentity = string.Empty;
            _settings.OutputMonitorKey = string.Empty;
        }

        RebuildDisplayPlan();
        UpdateMonitorHint();
        FollowGameDisplay(_serviceActive);
        SaveSettings();
        AppLog.Write($"output monitor: mode={_settings.OutputMonitorMode} index={_settings.OutputMonitorIndex} "
            + $"display={(string.IsNullOrEmpty(_settings.OutputMonitorIdentity) ? "<none>" : _settings.OutputMonitorIdentity)}");
        FooterStatus.Text = L10n.T("输出范围已更新；触摸板的落点会按新的范围重新计算。");
        UpdateAreaPreview();
    }

    private void OutputBackend_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
            return;

        var tag = (BackendCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "vmulti";
        _recentCapture = null;
        _tabletRetryAtMs = 0;
        _tabletRetryAttempts = 0;
        _settings.AutomaticGameOutput = tag == "auto";
        _settings.OutputBackend = tag == "auto" ? "tablet" : tag;
        _gameUsesPen = _settings.AutomaticGameOutput && _serviceActive && GameNeedsPen();

        // The player just chose a backend; a fallback latched from an earlier failure must not outvote that choice.
        if (_effectiveBackendOverride is not null)
        {
            _effectiveBackendOverride = null;
            AppLog.Write("backend chosen: clearing the temporary fallback");
            NotifyBackendOverrideChanged();
        }

        SaveSettings();
        UpdateBackendDetail();

        if (_serviceActive)
        {
            StopCapture();
            _receiverStartFailed = false;
            StartBackgroundCapture();
        }
    
        UpdateDriverPrompt();
        UpdateFirstRunNote();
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
            FooterStatus.Text = enabled ? L10n.T("已启用 Windows 开机自启动。") : L10n.T("已关闭 Windows 开机自启动。");
        }
        catch (Exception ex)
        {
            _loading = true;
            StartupCheckBox.IsChecked = !enabled;
            _loading = false;
            FooterStatus.Text = L10n.T("修改开机自启动失败：") + ex.Message;
        }
    }

    private void SaveSettings()
    {
        _settingsDirty = true;

        // One write of one immutable value: the frame thread either sees the old area or the new one.
        _areaSnapshot.Publish(CoordinateMapper.Snapshot(_settings));

        // Coalesce bursts: dragging a slider fires ValueChanged dozens of times per second, and a save is a
        // directory check, a backup copy, a write and a move - tens of milliseconds of synchronous disk work
        // on the UI thread. The in-memory settings are always current; only the file lags, and Closing
        // flushes it.
        _saveDebounce ??= CreateSaveDebounce();
        _saveDebounce.Stop();
        _saveDebounce.Start();
    }

    /// <summary>How long an edit waits before it is written; also the interval a retry returns to.</summary>
    private const double SettingsSaveDebounceMilliseconds = 300;

    private DispatcherTimer CreateSaveDebounce()
    {
        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(SettingsSaveDebounceMilliseconds)
        };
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

            // A retry timer that succeeded once must not keep the long interval for later edits.
            if (_saveDebounce is not null)
            {
                _saveDebounce.Interval = TimeSpan.FromMilliseconds(SettingsSaveDebounceMilliseconds);
            }
        }
        catch (Exception ex)
        {
            // The change is still only in memory. The comment here used to promise "the next tick retries", but the
            // tick stops itself before saving, so nothing retried and closing to the tray lost the change without a
            // trace. Schedule the retry explicitly, and use a long interval so a permanently failing disk is not
            // hammered three times a second.
            _settingsDirty = true;
            FooterStatus.Text = L10n.T("设置没能保存（") + ex.Message + L10n.T("）。已写好，会自动重试；退出前请留意这句。");
            AppLog.Write("settings save failed, retrying in 5s: " + LogSafeException.Describe(ex));

            if (_saveDebounce is not null)
            {
                _saveDebounce.Interval = TimeSpan.FromSeconds(5);
                _saveDebounce.Start();
            }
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
        if ((!_serviceActive && !_testListening) || _receiver is not null || _deviceRemoved
            || (!_testListening && !CanPublish))
            return;

        if (SelectedDevice is null)
        {
            // Nothing to read from: try again in a second instead of four times a second, and leave a trace of why the
            // screen says "active" while nothing is being captured.
            _receiverRetryAfterMs = MonotonicClock.Deadline(1_000);
            return;
        }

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
                AppLog.Write("tablet backend: start threw " + LogSafeException.Describe(ex));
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
                        StartBackgroundCapture();
                    return;
                }

                if (started)
                {
                    _tablet = backend;
                    _tabletRetryAttempts = 0;
                    _tabletRetryAtMs = 0;
                    _outputFault = OutputFault.None;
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
                    UseTemporaryPen(OutputFault.TabletAttach);
                }

                StartBackgroundCaptureCore();
            }));
        });
    }

    private void UseTemporaryPen(OutputFault reason)
    {
        // Deliberately NOT saved: the next activation starts with the configured device.
        _effectiveBackendOverride = "vmulti";
        _outputFault = reason;
        NotifyBackendOverrideChanged();
        _tabletRetryAtMs = MonotonicClock.Deadline(_tabletRetryAttempts < 3 ? 5_000 : 60_000);
        _tabletRetryAttempts = Math.Min(3, _tabletRetryAttempts + 1);
        AppLog.Write($"tablet unavailable ({reason}); using the virtual pen for this session if available");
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

        _gameBaseline = null;
        Interlocked.Exchange(ref _frameCount, 0);
        Interlocked.Exchange(ref _singleFrames, 0);
        Interlocked.Exchange(ref _multiFrames, 0);
        Interlocked.Exchange(ref _emptyFrames, 0);
        Interlocked.Exchange(ref _penWrites, 0);
        Interlocked.Exchange(ref _unchangedPenFrames, 0);
        _rawReportBase = _receiver?.RawReportCount ?? 0;
        _decodeBase = (_devices.Sum(d => d.HandleMismatchDrops), _devices.Sum(d => d.NoMatchingSlots),
            _devices.Sum(d => d.NoContactCountValue), _devices.Sum(d => d.SlotValueMissing));
        _declaredMismatchBase = _devices.Sum(device => device.Frames.DeclaredCountMismatches);
        _lastStatsFrames = 0;
        _lastStatsPenWrites = 0;
        _statsTimer.Start();

        try
        {
            var outputMessage = L10n.T("上一轮虚拟笔输出连接失败，点「高级设置」里的「刷新并重连」重试。");
            var useTablet = _serviceActive
                && string.Equals(EffectiveBackend, "tablet", StringComparison.OrdinalIgnoreCase);
            if (!_serviceActive)
                outputMessage = L10n.T("触点测试：只读取触摸板并显示触点，不输出笔输入。");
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

            // Retry a few times before asking the player to press anything: the usual cause is a transient write
            // failure while the window lost focus, and coming back should just work.
            var vmultiBlocked = _vmultiReconnectRequired && _vmultiAutoRetries >= MaxVMultiAutoRetries;
            if (vmultiBlocked && !_vmultiBlockedLogged)
            {
                _vmultiBlockedLogged = true;
                AppLog.Write($"output: VMulti stayed unavailable after {_vmultiAutoRetries} automatic retries; "
                    + "checking for recovery in the background");
            }

            if (_serviceActive && !useTablet && !vmultiBlocked)
            {
                if (_vmultiReconnectRequired)
                {
                    _vmultiAutoRetries++;
                    _vmultiReconnectRequired = false;
                    AppLog.Write($"output: retrying the VMulti device automatically ({_vmultiAutoRetries}/{MaxVMultiAutoRetries})");
                }

                if (!VMultiOutputDevice.TryOpen(out _vmultiOutput, out outputMessage))
                {
                    _outputFault = OutputFault.PenOpen;
                    if (_vmultiAutoRetries < MaxVMultiAutoRetries && EffectiveBackend == "vmulti")
                    {
                        _vmultiReconnectRequired = true;
                        _receiverRetryAfterMs = MonotonicClock.Deadline(1000 << _vmultiAutoRetries);
                        FooterStatus.Text = L10n.T("正在等待虚拟笔就绪，将自动重连。");
                        _statsTimer.Stop();
                        return;
                    }
                }
            }

            var outputEnabled = _tablet is { IsRunning: true } || _vmultiOutput is not null;
            if (outputEnabled)
            {
                _penProbeAtMs = 0;
                _tabletRetryAtMs = 0;
                _receiverRetryAfterMs = 0;
                // A start that worked must clear the previous failure: otherwise a later stop would
                // still report "start failed" and the status card would lie.
                _receiverStartFailed = false;
                _lastReceiverError = null;

                // Opening a pen handle alone does not prove it can write.
                if (!_serviceActive || useTablet)
                    _vmultiAutoRetries = 0;
                _vmultiBlockedLogged = false;
            }

            AppLog.Write($"capture start: device={SelectedDevice?.Name} output={outputEnabled} "
                + $"detail={outputMessage} mode={_settings.ActivationMode} tipDown={_settings.TipDownOnContact}");
            var gateRequired = _settings.SuppressNativeMouseMove || useTablet;

            // A gate whose thread refused to exit still owns a live global hook: reusing it is right, installing a
            // second one would filter every mouse message twice.
            if (_mouseGate is not null && _mouseGate.IsShutDown)
            {
                try { _mouseGate.Dispose(); } catch { }
                _mouseGate = null;
            }

            if (outputEnabled && gateRequired && _mouseGate is null)
            {
                _mouseGate = NativeMouseGate.TryInstall(out var gateError);
        if (_mouseGate is not null)
        {
            // Enable it here as well: UpdateActivationStatus() short-circuits when its rendered snapshot did
            // not change, which happens on every restart with identical settings, and then the new hook
            // would sit installed but switched off (measured once as "installed" with zero suppressions).
            _mouseGate.SetEnabled(gateRequired && outputEnabled && CanPublish);
        }
                if (useTablet && !_settings.SuppressNativeMouseMove)
                    AppLog.Write("mouse gate installed (forced): the virtual tablet is an absolute pen and "
                        + "must not be mixed with the touchpad's own relative movement");

                AppLog.Write(_mouseGate is null
                    ? "mouse gate unavailable: " + gateError
                    : "mouse gate installed");
                if (_mouseGate is null)
                    FooterStatus.Text = FilterAdvice.Name + L10n.T("不可用：") + FilterAdvice.Missing + gateError;
            }

            // The window owns the shortcut so a paused player can resume even after leaving the game.
            // Relative-movement suppression is handled by NativeMouseGate: the upstream low-level
            // hook cannot tell the virtual pen apart from a real mouse, which froze the cursor.
            _receiver = new TouchpadReceiver(device, integration: false, suppressRelative: false,
                alternatives: _settings.AutomaticTouchpad ? _devices : null,
                canChoose: () => CanPublish || _testListening);
            _lastInputError = null;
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
            if (outputEnabled && !_settings.FirstRunAcknowledged)
            {
                _settings.FirstRunAcknowledged = true;
                SaveSettings();
            }
            HideFirstRunNote();
            _lastPublished.Reset();
            using (var self = Process.GetCurrentProcess())
                _captureStartedCpuMs = self.TotalProcessorTime.TotalMilliseconds;

            // A new session is live: clear the "stopping" flag here, on the successful path. It used to be
            // cleared only in the failure handler, so after the first stop it stayed set for the rest of the
            // process - real output failures were logged as teardown noise, the VMulti failure handler never
            // ran, and every frame wrote a log line on the input thread.
            _captureStopping = false;

            // Every session gets a number, and a frame handler only acts if it still owns the current one. Stop used
            // to rely on Join(2000) alone; when that times out the old reader is explicitly left running, and
            // without this the abandoned thread could drive the pen of the session that replaced it.
            int generation;
            lock (_frameStateLock) generation = Interlocked.Increment(ref _frameGeneration);
            _receiver.Frame += frame => Receiver_Frame(frame, generation);
            _receiver.Error += error => Receiver_Error(error, generation);
            _receiver.Removed += () => Receiver_Removed(generation);

            if (outputEnabled)
            {
                var tabletLive = _tablet is { IsRunning: true };
                VMultiStatusText.Text = tabletLive ? L10n.T("虚拟数位板已连上") : L10n.T("兼容 VMulti 已连接");
                VMultiDetailText.Text = outputMessage + L10n.T(" 触摸板单指接触将作为绝对坐标笔输入。当前触摸板不提供真实压感，按下时使用数字笔尖状态。");
                InputPreviewText.Text = L10n.T("虚拟笔输出已连接。单指移动控制笔尖，抬手时释放。");
                FooterStatus.Text = tabletLive
                    ? L10n.T("虚拟数位板输出已启动（仅在当前激活状态存在）。")
                    : L10n.T("绝对坐标虚拟笔输出已启动。");
            }
            else
            {
                if (_serviceActive)
                {
                    if (_outputFault == OutputFault.None) _outputFault = OutputFault.PenOpen;
                    _penProbeAtMs = MonotonicClock.Deadline(15_000);
                    VMultiStatusText.Text = L10n.T("正在等待输出设备");
                    VMultiDetailText.Text = L10n.T("已保留原生触摸板操作。检测到虚拟笔就绪后将自动重连。");
                    RefreshVMultiStatus();
                }
                InputPreviewText.Text = L10n.T("触点预览已启动，当前不输出定位。");
                FooterStatus.Text = _serviceActive ? L10n.T("正在等待输出设备就绪。") : L10n.T("触点测试中。");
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
                AppLog.Write("capture start failed: " + LogSafeException.Describe(ex));
            }

            _receiverRetryAfterMs = MonotonicClock.Deadline(5_000);
            FooterStatus.Text = L10n.T("无法启动后台输入监听：") + ex.Message;
        }

        UpdateActivationStatus();
    }

    // Only allocate dispatcher closures on an actual source change or output error.
    private void PostActivePad(TouchpadDevice winner, int generation) =>
        Dispatcher.BeginInvoke(new Action(() => RememberActivePad(winner, generation)));

    private void PostFrameFailure(Exception error, int generation) =>
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (generation == Volatile.Read(ref _frameGeneration))
                HandleVMultiOutputFailure(error);
        }));

    private void Receiver_Frame(TouchFrame frame) => Receiver_Frame(frame, Volatile.Read(ref _frameGeneration));

    /// <summary>
    /// A frame from a reader that no longer owns the session is dropped. Stop leaves an unresponsive reader running
    /// on purpose (Join times out), and without this it would keep writing the pen of whatever session replaced it.
    /// </summary>
    private void Receiver_Frame(TouchFrame frame, int generation)
    {
        if (generation != Volatile.Read(ref _frameGeneration))
            return;

        if (_receiver?.ActiveDevice is { } winner && _selectedDevicePath != winner.Path)
        {
            _selectedDevicePath = winner.Path;
            PostActivePad(winner, generation);
        }

        var startedTicks = Stopwatch.GetTimestamp();
        try
        {
            Receiver_FrameCore(frame, generation);
        }
        finally
        {
            var elapsedUs = (Stopwatch.GetTimestamp() - startedTicks) * 1_000_000L / Stopwatch.Frequency;
            lock (_frameStateLock)
            {
                if (generation == _frameGeneration)
                    _frameLatencyMicroseconds[Interlocked.Increment(ref _frameLatencyIndex) & FrameLatencyMask] =
                        (int)Math.Min(elapsedUs, int.MaxValue);
            }
        }
    }

    /// <summary>
    /// One decoded frame to one pen position, with no smoothing, interpolation or prediction anywhere in the path.
    ///
    /// That is a design decision, not an omission: osu! judges aim by where the pen was, and any smoothing adds
    /// latency plus a lag curve the player cannot compensate for. A dropped frame shows up as a straight-line jump
    /// to the next position - predictable - instead of a curved approximation that overshoots on fast flicks.
    /// The stale-contact watchdog (see <see cref="CheckStaleContact"/>) is the only timing rule on this path.
    /// </summary>
    /// <summary>
    /// Holds the lift back for one frame's worth of time. Returns true when the lift was deferred, in which case the
    /// caller must not release anything yet; the timer releases the pen if no contact returns.
    /// </summary>
    private bool TryDeferLift()
    {
        // Nothing is pressed, or the compatibility pen was already released by the stale-contact watchdog:
        // there is no lift to defer.
        if (_liftDeferredAtTick != long.MinValue || _penHeldStale)
            return false;

        if (Interlocked.Read(ref _penWrites) == 0)
            return false;

        _liftDeferredAtTick = Environment.TickCount64;

        // This runs on the Raw Input thread, whose dispatcher only pumps Win32 messages - a DispatcherTimer
        // created here would never tick and the pen would stay down until the 30 s watchdog. Start it on the UI
        // dispatcher instead; the deferred state above is already set, so the frame path can return right away.
        if (Dispatcher.CheckAccess())
        {
            StartLiftTimer();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                // A contact may have come back while the message was in flight.
                if (_liftDeferredAtTick == long.MinValue)
                    return;

                StartLiftTimer();
            }));
        }

        return true;
    }

    private void StartLiftTimer()
    {
        if (!Dispatcher.CheckAccess())
        {
            // Belt and braces: a timer created off the UI thread can never fire, and a pen that never lifts is
            // worse than one that lifts a frame early.
            AppLog.Write("lift timer would be created off the UI thread: lifting immediately instead");
            _liftDeferredAtTick = long.MinValue;
            ApplyLift();
            return;
        }

        _liftTimer ??= CreateLiftTimer();
        _liftTimer.Stop();
        _liftTimer.Start();
    }

    private DispatcherTimer CreateLiftTimer()
    {
        var timer = new DispatcherTimer(DispatcherPriority.Send)
        {
            Interval = TimeSpan.FromMilliseconds(LiftDebounce.ConfirmationMilliseconds)
        };

        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!LiftDebounce.Confirmed(_liftDeferredAtTick, Environment.TickCount64))
                return;

            _liftDeferredAtTick = long.MinValue;
            ApplyLift();
        };

        return timer;
    }

    /// <summary>
    /// A pen write is a synchronous device call on the raw-input thread, so a slow one delays every frame behind it.
    /// The tablet backend already bounds that with a 16-report queue that drops the oldest; the virtual pen path has
    /// no queue at all, so a blocked write is only visible if it is said out loud. Rate limited to once a second.
    /// </summary>
    private void NoteSlowPenWrite(long elapsedTicks)
    {
        var elapsedMs = elapsedTicks * 1000d / Stopwatch.Frequency;
        if (elapsedMs < SlowPenWriteMilliseconds)
            return;

        var now = Environment.TickCount64;
        if (now - _lastSlowWriteLogTick < 1000)
            return;

        _lastSlowWriteLogTick = now;
        Interlocked.Increment(ref _slowPenWrites);
        AppLog.Write($"slow pen write: {elapsedMs:F1} ms (threshold {SlowPenWriteMilliseconds} ms)");
    }

    /// <summary>Whatever "lift" means for the current backend, in one place.</summary>
    /// <summary>
    /// One trace line per second at most. A stationary finger produces an empty frame per poll, and each line is a
    /// synchronous file append behind a lock the UI thread also takes.
    /// </summary>
    private bool NoteTraceThrottled()
    {
        var now = Environment.TickCount64;
        var last = Volatile.Read(ref _lastTraceLogMs);
        if (now - last < 1000)
            return false;

        return Interlocked.CompareExchange(ref _lastTraceLogMs, now, last) == last;
    }

    private void ApplyLift()
    {
        if (!CanPublish) return;
        if (_tablet is { IsRunning: true } tabletOnLift && _tabletHasPosition)
            tabletOnLift.Hover(_tabletX, _tabletY);
        else
        {
            _tablet?.Release();
            if (SettingsStore.TraceReports && NoteTraceThrottled())
                AppLog.Write("tablet report: out of range");
        }

        _vmultiOutput?.Release();
        _mouseGate?.ReleasePen();
        _penClicks.TryEndContact(out _, out _);
    }

    private void Receiver_FrameCore(TouchFrame frame, int generation)
    {
        Interlocked.Increment(ref _frameCount);
        var points = frame.Points;

        // Two lines per session, at the moment they happen: how long the pad took to say anything at all, and how
        // long it took to say something with a finger on it. "It never worked" and "it took four seconds" look the
        // same in a statistics line every two seconds.
        if ((_firstFrameLogged == 0 || (_firstContactLogged == 0 && points.Count > 0))
            && _captureStartedAtUtc is { } startedAt)
        {
            var sinceStartMs = (long)Math.Max(0, (DateTimeOffset.UtcNow - startedAt).TotalMilliseconds);

            if (_firstFrameLogged == 0 && Interlocked.CompareExchange(ref _firstFrameLogged, 1, 0) == 0)
                AppLog.Write($"input: first decoded frame +{sinceStartMs}ms (points={points.Count})");

            if (points.Count > 0 && _firstContactLogged == 0
                && Interlocked.CompareExchange(ref _firstContactLogged, 1, 0) == 0)
            {
                AppLog.Write($"input: first contact +{sinceStartMs}ms (points={points.Count})");
            }
        }
        if (points.Count == 0)
            Interlocked.Increment(ref _emptyFrames);

        if (_diagnoseUntil is not null)
        {
            if (points.Count == 0) Interlocked.Increment(ref _diagEmptyFrames);
            else if (points.Count == 1) Interlocked.Increment(ref _diagSingleFrames);
            else Interlocked.Increment(ref _diagMultiFrames);
        }
        var contactCount = frame.ContactCount;
        var output = _vmultiOutput;

        lock (_outputLock)
        if (CanPublish && generation == Volatile.Read(ref _frameGeneration) && (output is not null || _tablet is { IsRunning: true }))
        {
            try
            {
                // Which finger may the pen press on? A second finger lifts it (by design), and after that the
                // next press must come from a clean single contact - otherwise brushing the pad would "click"
                // on whichever finger happened to remain. See PenContactGate.
                var contactAction = PenContactGate.Decide(_penContactId, points.Count,
                    points.Count == 1 ? points[0].Id : 0, _penAwaitCleanContact);

                if (TouchpadControl.Enabled && contactAction == PenContactAction.Press && contactCount == 1 && points.Count == 1)
                {
                    _penContactId = points[0].Id;
                    _penAwaitCleanContact = false;
                    // The contact came back before the lift was confirmed: nothing was ever released, so a
                    // stroke that flickers through an empty frame stays one stroke.
                    _liftDeferredAtTick = long.MinValue;
                    var mapped = CoordinateMapper.Map(points[0], _areaSnapshot.Read());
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
                    var sampleGeneration = _lastPublished.Generation;
                    var writeStarted = Stopwatch.GetTimestamp();
                    bool sent = true;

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

                        if (!tablet.Publish(
                            _tabletX,
                            _tabletY,
                            tipDown,
                            tipDown ? PressureScale.ToTarget(_settings.PenPressure, TabletPenReport.MaxPressure) : (ushort)0)) return;
                    }
                    else
                    {
                        var outX = (ushort)Math.Round(Math.Clamp(mappedForOutput.X, 0d, 1d) * 32767d);
                        var outY = (ushort)Math.Round(Math.Clamp(mappedForOutput.Y, 0d, 1d) * 32767d);
                        sent = output!.SendPen(outX, outY, tipDown, tipDown ? (ushort)_settings.PenPressure : (ushort)0);
                    }
                    lock (_frameStateLock)
                    {
                        if (_captureStopping || generation != _frameGeneration) return;
                        // Record success only after the backend accepted the sample. Never log its coordinates here.
                        if (sent && _firstWriteLogged == 0 && Interlocked.CompareExchange(ref _firstWriteLogged, 1, 0) == 0)
                        {
                            var sinceStart = _captureStartedAtUtc is { } start
                                ? (long)Math.Max(0, (DateTimeOffset.UtcNow - start).TotalMilliseconds)
                                : -1;
                            AppLog.Write($"output: first pen write +{sinceStart}ms backend={EffectiveBackend}");
                        }
                        if (sent) NoteSlowPenWrite(Stopwatch.GetTimestamp() - writeStarted);

                        var sample = new PublishedSample(
                            points[0].X, points[0].Y,
                            points[0].RawX, points[0].RawY,
                            mapped.X, mapped.Y,
                            mappedForOutput.X, mappedForOutput.Y,
                            usingTablet ? "tablet" : "vmulti",
                            tipDown, sampleGeneration, _selectedDevicePath,
                            DateTimeOffset.UtcNow);

                        _lastPublished.Publish(sampleGeneration, sample);
                        TouchpadControl.NotifyAbsoluteOutput();
                        UpdateGate(gateMapped);
                        // Repeated positions still prove the finger is present for the stale-contact timer.
                        var wroteAt = Environment.TickCount64;
                        var previousWrite = _lastPenWriteTick;
                        if (previousWrite != 0)
                        {
                            var gap = (int)Math.Min(int.MaxValue, wroteAt - previousWrite);
                            if (gap > _longestPenGapMs)
                                _longestPenGapMs = gap;
                        }

                        _lastPenWriteTick = wroteAt;
                        _penHeldStale = false;
                        _staleContactNoted = false;
                        Interlocked.Increment(ref _singleFrames);
                        if (sent) Interlocked.Increment(ref _penWrites);
                        else Interlocked.Increment(ref _unchangedPenFrames);
                    }
                }
                else
                {
                    if (LiftDebounce.Applies(_settings.TipDownOnContact) && TryDeferLift())
                        return;

                    // A pen that is not pressing must not keep a finger bound: the next press has to be a clean one.
                    if (points.Count > 1)
                        _penAwaitCleanContact = true;
                    else
                    {
                        _penContactId = null;
                        _penAwaitCleanContact = false;
                    }

                    _penClicks.TryEndContact(out _, out _);
                    if (_tablet is { IsRunning: true } tabletOnLift && _tabletHasPosition)
                        tabletOnLift.Hover(_tabletX, _tabletY);
                    else
                    {
                        _tablet?.Release();
                        if (SettingsStore.TraceReports && NoteTraceThrottled())
                            AppLog.Write("tablet report: out of range");
                    }

                    output?.Release();
                    lock (_frameStateLock)
                    {
                        if (_captureStopping || generation != _frameGeneration) return;
                        _mouseGate?.ReleasePen();
                        if (contactCount > 1)
                            Interlocked.Increment(ref _multiFrames);
                    }
                }
            }
            catch (Exception ex)
            {
                // A teardown that races a frame is not a backend failure: reporting it as one would set
                // _vmultiReconnectRequired and disable VMulti for the rest of the session.
                if (_captureStopping)
                    AppLog.Write("frame dropped during capture stop: " + ex.GetType().Name);
                else
                    PostFrameFailure(ex, generation);
            }
        }

        // The preview is a picture of what the finger is doing, so showing the newest sample is enough.
        // Posting one work item per frame (up to several hundred per second) kept the UI thread busy even
        // while the window was hidden; now at most one render is queued and nothing is posted when nobody
        // can see the result.
        lock (_frameStateLock)
        {
            if (generation != Volatile.Read(ref _frameGeneration)) return;
            _pendingPreview = frame;
        }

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
            if (_receiver is null || ReadPreview() is not { } latest || !IsVisible || IsMinimized)
                return;

            _lastPreviewRender = Environment.TickCount64;
            UpdateAreaPreviewDot(latest.Points, latest.ContactCount);

            if (DeviceTestTab.IsSelected)
                UpdateTouchPreview(latest.Points, latest.ContactCount);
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
        if (!_testListening && _serviceActive)
        {
            // A test while the real session is running would leave both flags set: the log would claim "preview only"
            // while the tablet stayed mounted and the pen kept writing.
            _testListening = false;
            AppLog.Write("touch test: refused while the real session is active");
            FooterStatus.Text = L10n.T("现在正在为游戏输出，触点测试只在没有输出时可用；要单独测试就先切到别的程序。");
            UpdateTouchTestButton();
            return;
        }

        _testListening = !_testListening;
        if (_testListening) _recentCapture = null;
        AppLog.Write(_testListening ? "touch test: listening (preview only)" : "touch test: stopped");

        if (_testListening)
        {
            _deviceRemoved = false;
            _receiverStartFailed = false;
            _receiverRetryAfterMs = 0;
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

        TouchTestButton.Content = _testListening ? L10n.T("停止触点测试") : L10n.T("开始触点测试");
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
                ? L10n.F($"按触摸板真实比例显示：{SelectedDevice!.Width:F0} × {SelectedDevice.Height:F0} mm（{aspect:F2}:1）。把手指放上去移动，圆点应跟随手指位置。")
                : L10n.T("触摸板尺寸未知，画布按 16:9 显示。把手指放上去移动，圆点应跟随手指位置。");
    }

    /// <summary>
    /// Rebuilds the "what should I do" list next to the touch test. Every row is derived from state the
    /// window already knows, so the user does not have to interpret logs or guess why input is missing.
    /// </summary>
    private void UpdateChecklist(bool force = false)
    {
        if (ChecklistPanel is null || ChecklistSummary is null)
            return;

        // The text lives in ChecklistComposer so every rule can be tested; this method only gathers facts and lays
        // the rows out.
        var facts = new ChecklistFacts
        {
            SelectedDeviceName = SelectedDevice is { } selectedPad ? DeviceLabel(selectedPad) : null,
            DeviceCount = _devices.Count,
            DeviceRemoved = _deviceRemoved,

            BackendIsTablet = string.Equals(PreferredBackend, "tablet", StringComparison.OrdinalIgnoreCase),
            // The same rule the first-step card uses. It used to compare the process name against "osu!.exe", but
            // ProcessName has no extension, so the red dot could never appear - a fact that is always false.
            ForegroundIsStable = FirstStep.IsStable(_foregroundApplication?.ProcessName,
                _foregroundApplication?.ExecutablePath, _editions),
            DriverInstalled = !(VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive),
            TabletRunning = _tablet is { IsRunning: true },
            VMultiConnected = _vmultiOutput is not null,

            ServiceActive = _serviceActive,
            Frames = Interlocked.Read(ref _frameCount),
            PenWrites = Interlocked.Read(ref _penWrites),
            SlowWrites = Interlocked.Read(ref _slowPenWrites),
            SingleFrames = Interlocked.Read(ref _singleFrames),
            MultiFrames = Interlocked.Read(ref _multiFrames),
            LongestGapMs = _longestPenGapMs,

            ActivationMode = _settings.ActivationMode,
            ActivationModeLabel = ActivationModeLabel(_settings.ActivationMode),
            WhitelistCount = _settings.WhitelistApplications.Count,

            OutputMonitorMode = _settings.OutputMonitorMode,
            MonitorCount = MonitorLists().Count,

            TipDownOnContact = _settings.TipDownOnContact,
            SuppressNativeMouseMove = _settings.SuppressNativeMouseMove,
            FilterRunning = _mouseGate is not null,
            ReceiverAlive = _receiver is not null,

            AreaWidth = _settings.AreaWidth,
            AreaHeight = _settings.AreaHeight,
            RotationDegrees = _settings.RotationDegrees,

            TestListening = _testListening,
            OutputLive = _vmultiOutput is not null || _tablet is { IsRunning: true },

            // Filled in after the change check: this is a full SetupAPI enumeration and the checklist is
            // asked to update four times a second.
            ForeignPen = null
        };

        facts = facts with { ForeignPen = FindForeignPen() };
        var rows = ChecklistComposer.Compose(facts);
        var summary = ChecklistComposer.Summary(rows);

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
        var plan = _displayPlan;
        var position = plan.FollowGame ? _gameDisplay?.Map(mapped) ?? mapped
            : plan.Fixed?.Map(mapped) ?? plan.Desktop?.Map(mapped) ?? mapped;
        return (position, position);
    }

    private sealed record DisplayPlan(bool FollowGame, GameDisplay? Fixed, DipDesktop.Plan? Desktop,
        int Index, bool Missing);
    private volatile DisplayPlan _displayPlan = new(true, null, null, 0, false);

    private void RebuildDisplayPlan()
    {
        var displays = MonitorLists();
        var mode = _settings.OutputMonitorMode;
        var spans = displays.Select(m => new MonitorSpan(m.X, m.Y, m.Width, m.Height, m.Scale)).ToArray();
        var (x, y, width, height) = PointerInterop.VirtualScreen();
        var (index, temporary) = MonitorIdentity.Resolve(_settings.OutputMonitorIdentity, _settings.OutputMonitorKey,
            _settings.OutputMonitorIndex, spans, displays.Select(m => m.Key).ToArray());
        var missing = mode == "index" && temporary;
        var (tx, ty, tw, th) = MonitorTargets.Resolve(mode, index, displays);
        var target = mode is "index" or "primary"
            ? GameDisplay.Create(tx, ty, tx + tw, ty + th, x, y, width, height) : null;
        _displayPlan = new(mode == "game", target, mode == "all" ? new DipDesktop.Plan(spans, width, height) : null,
            index, missing);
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
        if (_mouseGate is null)
            return;

        try { _mouseGate.Dispose(); } catch { }

        // Dispose only asks the hook thread to quit and waits two seconds. If it did not go, its global hook is
        // still installed and filtering every mouse message; creating a second gate at the next start would mean
        // two hooks doing the same job. Keep the survivor and reuse it instead.
        if (_mouseGate.IsShutDown)
        {
            _mouseGate = null;
            return;
        }

        AppLog.Write("mouse filter thread did not stop: keeping the existing hook instead of installing a second one");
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
                ? "touchpad mapping enabled"
                : "touchpad mapping paused");

            // The toggle lives in the receiver, so nothing else tells the window to redraw; without
            // this the header keeps claiming it is working while output is paused.
            UpdateActivationStatus();
        }

        CheckStaleContact();
        var frames = Interlocked.Read(ref _frameCount);
        var penWrites = Interlocked.Read(ref _penWrites);
        if (penWrites > 0 && _vmultiOutput is not null)
            _vmultiAutoRetries = 0;

        // Raw reports vs decoded frames is the one comparison that tells "the pad never reported" apart from
        // "it reported and we dropped everything". The line used to be skipped whenever nothing moved, so a
        // session where the pen did nothing wrote nothing at all - the exact session a support conversation is about.
        var rawReports = _receiver?.RawReportCount ?? 0;
        var decoded = Interlocked.Read(ref _singleFrames) + Interlocked.Read(ref _multiFrames)
                      + Interlocked.Read(ref _emptyFrames);

        _lastStatsFrames = frames;
        _lastStatsPenWrites = penWrites;
        AppLog.Write($"latency: frame p50={FrameLatencyPercentile(0.50)}us p95={FrameLatencyPercentile(0.95)}us");
        // A queue overrun differs from intentionally skipping an unchanged pen report.
        var droppedByBackend = _tablet?.DroppedCount ?? 0;

        AppLog.Write($"stats: raw={rawReports} frames={frames} decoded={decoded} "
            + $"outputDropped={droppedByBackend} unchanged={Interlocked.Read(ref _unchangedPenFrames)} "
            + $"single={Interlocked.Read(ref _singleFrames)} multi={Interlocked.Read(ref _multiFrames)} "
            + $"empty={Interlocked.Read(ref _emptyFrames)} penWrites={penWrites} "
            + $"longestGap={_longestPenGapMs}ms slowWrites={Interlocked.Read(ref _slowPenWrites)} "
            + $"gateSuppressed={GateCount(_mouseGate?.SuppressedCount)} gatePassed={GateCount(_mouseGate?.PassedCount)} "
            + $"gatePromoted={GateCount(_mouseGate?.PromotedCount)} gateAwayFromPen={GateCount(_mouseGate?.SuppressedAwayFromPen)} "
            + $"gatePromotedButtons={GateCount(_mouseGate?.SuppressedPromotedButton)} gateAtPen={GateCount(_mouseGate?.PassedAtPenCount)}");
    }

    /// <summary>
    /// A precision touchpad has no hover state, so a dropped frame stream (driver hiccup, session
    /// switch, device removal) would otherwise leave the pen pressed forever. If no frame has written
    /// for a second, lift the pen; the next real frame brings it straight back.
    /// </summary>
    private void CheckStaleContact()
    {
        if (!CanPublish || _penHeldStale)
            return;

        var writes = Interlocked.Read(ref _penWrites);
        var lastWrite = Volatile.Read(ref _lastPenWriteTick);
        var now = Environment.TickCount64;
        var idle = now - lastWrite;

        switch (StaleContact.Decide(writes, idle))
        {
            case StaleContactAction.None:
                return;

            case StaleContactAction.Note:
                // A resting finger produces no frames at all, so this is the normal state of holding an aim.
                // Say it once, keep the pen exactly where it is, and wait for the abandoned threshold.
                if (!_staleContactNoted)
                {
                    _staleContactNoted = true;
                    AppLog.Write($"no frame for {idle} ms while a contact is down: keeping the pen (a resting finger reports nothing)");
                }

                return;

            default:
                break;
        }

        _staleContactNoted = false;

        _penHeldStale = true;
        try
        {
            if (_tablet is { IsRunning: true } tablet && _tabletHasPosition)
                tablet.Hover(_tabletX, _tabletY);
            else
                _tablet?.Release();
        }
        // Teardown: a throw here would mask whatever failed above it, and the pen is going away anyway.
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
    private bool CheckTabletAttachment()
    {
        if (_tablet is not { IsRunning: false } || !CanPublish) return false;
        StopCapture();
        _vmultiAutoRetries = 0;
        _vmultiReconnectRequired = false;
        _receiverRetryAfterMs = 0;
        UseTemporaryPen(OutputFault.TabletDetached);
        StartBackgroundCapture();
        UpdateActivationStatus();
        return true;
    }

    private void HandleVMultiOutputFailure(Exception exception)
    {
        if (_vmultiReconnectRequired)
            return;

        _outputFault = OutputFault.PenWrite;
        // A failure posted by the final game frame may reach the dispatcher after focus
        // has changed. Keep its game counters and display mapping, but correct the outcome.
        if (_pendingDeactivationMs != 0 && _recentCapture is { } last && last.Device == SelectedDevice)
            _recentCapture = (last.Time, last.Device,
                last.Facts with { OutputConnected = false, OutputFailure = OutputFault.PenWrite }, last.Repair);
        if (PreferredBackend == "tablet" && _tabletRetryAtMs == 0)
            _tabletRetryAtMs = MonotonicClock.Deadline(5_000);
        _vmultiReconnectRequired = true;
        _receiverRetryAfterMs = MonotonicClock.Deadline(1000 << Math.Min(_vmultiAutoRetries, MaxVMultiAutoRetries));
        _receiverStartFailed = true;
        StopCapture();
        AppLog.Write("output failure: " + LogSafeException.Describe(exception));
        VMultiStatusText.Text = L10n.T("虚拟笔输出发生错误");
        VMultiDetailText.Text = L10n.T("已释放笔状态，正在自动重连。");
        FooterStatus.Text = L10n.T("虚拟笔输出失败，已停止监听并恢复原生触摸板行为。");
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
                ? L10n.F($"检测到 {contactCount} 个触点，但当前帧没有活动触点。")
                : L10n.T("当前无触点。");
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
                L10n.F($"原始：{value.Point.X}, {value.Point.Y}    映射：{value.X * 100:F1}%, {value.Y * 100:F1}%");
        }
        else
        {
            InputPreviewText.Text =
                L10n.F($"活动触点：{points.Count} / {contactCount}    ") + string.Join("  ·  ", details);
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
        var totals = CaptureTotals(sampleStale);
        return _gameBaseline == null ? totals : totals.SinceGameSwitch(_gameBaseline);
    }

    private DiagnosticFacts CaptureTotals(bool sampleStale = false)
    {
        var devices = _devices;
        RejectedTouchpad[] rejected;
        lock (TouchpadDiscovery.Rejected) rejected = TouchpadDiscovery.Rejected.ToArray();

        return new DiagnosticFacts
        {
            Game = _activeGame,
            WaitingForGames = WaitingDriverNeeds,
            OutputFailure = _serviceActive ? _outputFault : OutputFault.None,
            Route = !_settings.AutomaticGameOutput ? "fixed" : _serviceActive && _activeOverride ? "override" : "auto",
            PenDriver = _vmultiOutput != null || _penReady == true ? "ready" : _penConflict ? "conflict"
                : _penInstalled ? "unavailable" : _penReady == false ? "missing" : "unchecked",
            ReportBytes = SelectedDevice?.ObservedReportLength ?? SelectedDevice?.InputLength,
            AutomaticTouchpad = _settings.AutomaticTouchpad,
            DescriptorStatus = SelectedDevice?.DescriptorStatus,
            DisplayRoute = _displayPlan.Missing ? "fallback" : _settings.OutputMonitorMode,
            FollowsGameDisplay = _settings.OutputMonitorMode == "game" && EffectiveBackend == "vmulti" && _gameDisplay is not null,
            TipEnabled = _settings.TipDownOnContact,
            ForegroundIsSelf = _foregroundIsSelf,
            ForegroundMatchesRules = _foregroundApplication is not null
                && ForegroundRoute.Active,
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

            EnumerationRan = TouchpadDiscovery.DiscoveredAtUtc is not null,
            DeviceRemoved = _deviceRemoved,
            OutputConnected = _vmultiOutput is not null || _tablet is { IsRunning: true },
            HotkeyAvailable = _pauseShortcut ?? true,
            HotkeyError = _pauseShortcutError,
            ForegroundApplication = _foregroundApplication?.ProcessName,
            // Through the cache: this runs every two seconds via UpdateLiveHint, and a full display enumeration
            // each time is a Win32 call nobody asked for.
            MonitorCount = MonitorLists().Count,
            DevicesRejected = (int)(TouchpadDiscovery.HidDevices - TouchpadDiscovery.Accepted),
            // Prefer a device that got past the usage-page check: those are digitizers that failed later,
            // which is far more informative than a mouse being rejected for not being a touchpad.
            FirstRejectionReason = rejected.FirstOrDefault(r => r.UsagePage == 13 && r.Usage == 5)?.Reason
                ?? rejected.FirstOrDefault()?.Reason,

            OutputBackend = PreferredBackend,
            VirtualTabletRunning = _tablet is { IsRunning: true },
            UsbIpClientFound = VirtualTabletBackend.ClientInstalled,
            UsbIpUnresponsive = VirtualTabletBackend.DriverUnresponsive,

            CaptureSeconds = _captureStartedAtUtc is { } started
                ? Math.Max(0, (DateTimeOffset.UtcNow - started).TotalSeconds)
                : 0,
            // Session-scoped on purpose: the per-device counters live for the whole process, so using them
            // here made a session that had not received anything yet look like "decoded frames, no contacts".
            // RawReports counts everything the device sent; FramesDecoded counts what came out of the decoder.
            // They used to be the same counter, which made "decode-failed" impossible to reach.
            RawReports = Math.Max(0, (_receiver?.RawReportCount ?? 0) - _rawReportBase),
            FramesDecoded = Interlocked.Read(ref _frameCount),
            FramesWithNoContacts = Interlocked.Read(ref _emptyFrames),
            HandleMismatchDrops = Math.Max(0, devices.Sum(device => device.HandleMismatchDrops) - _decodeBase.Handle),
            NoMatchingSlots = Math.Max(0, devices.Sum(device => device.NoMatchingSlots) - _decodeBase.Slots),
            NoContactCountValue = Math.Max(0, devices.Sum(device => device.NoContactCountValue) - _decodeBase.Count),
            SlotValueMissing = Math.Max(0, devices.Sum(device => device.SlotValueMissing) - _decodeBase.Missing),
            // Session-scoped like the rest: a lifetime total would keep telling a new session about the past.
            DeclaredCountMismatches = Math.Max(0,
                devices.Sum(device => device.Frames.DeclaredCountMismatches) - _declaredMismatchBase),
            PenWrites = Interlocked.Read(ref _penWrites),
            UnchangedPenFrames = Interlocked.Read(ref _unchangedPenFrames),
            TabletQueueDrops = _tablet?.DroppedCount ?? 0,
            HasConfidenceField = devices.Any(device =>
                device.Fields.Any(field => field.Page == 0x0D && field.Usage == 0x47 && field.Button)),

            SampleStale = sampleStale,
            EffectiveBackend = EffectiveBackend,
            GateAvailable = _mouseGate is not null,
            GateSuppressed = _mouseGate?.SuppressedCount ?? -1,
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

        UpdateTouchTestHint();
        var findings = WithDiagnoseFinding(DiagnosticAnalyzer.Analyze(BuildLiveFacts()));
        UpdateHeaderStatus(DiagnosticAnalyzer.OverallStatus(findings));

        // Keep the "one step left" box in step with the decision below; it used to be refreshed only on startup,
        // on a driver install and on a backend change, so it could outlive the reason it appeared.
        UpdateDriverPrompt();

        // The top card always answers "what now":
        //   - a blocking step wins outright (no conclusion about frames matters while the backend cannot write);
        //   - otherwise a High severity problem is more urgent than "open your game";
        //   - otherwise the step itself is the message, so the card is never empty and never contradicts itself.
        var step = CurrentFirstStep();
        var top = DiagnosticAnalyzer.TopForHint(findings);

        if (step.Blocking)
        {
            ShowLiveHint(step.Sentence, DiagnosticAnalyzer.High, step.ActionId, prefixNeeded: false);
            return;
        }

        if (top is not null && top.Severity == DiagnosticAnalyzer.High)
        {
            if (LiveHintText.Text != HintText(top))
                AppLog.Write($"verdict changed: {top.Severity}/{top.Code}");

            ShowLiveHint(top.Message, DiagnosticAnalyzer.High, top.Action);
            return;
        }

        ShowLiveHint(step.Sentence, DiagnosticAnalyzer.Info, step.ActionId, prefixNeeded: false);
    }

    private void UpdateTouchTestHint()
    {
        TouchTestHint.Visibility = _diagnoseUntil is null ? Visibility.Visible : Visibility.Collapsed;
        TouchTestHint.Text = _recentCapture is { } capture && Environment.TickCount64 - capture.Time < 120_000
            ? L10n.T("测试会清除上次游戏的诊断信息。如需反馈，请先点「提交问题」。")
            : L10n.T("想检查触摸板？点下方按钮，用单指画圈 30 秒。");
    }

    private static string HintText(DiagnosticFinding finding) =>
        finding.Severity == DiagnosticAnalyzer.High ? L10n.T("需要处理：") + finding.Message : L10n.T("注意：") + finding.Message;


    /// <summary>
    /// When the first step is "nothing to do", the card goes away instead of saying so. The README has promised this
    /// for a long time ("no sentence at all is good news") and nothing ever called the hide path.
    /// </summary>
    private void HideWhenNothingToDo(FirstStepAdvice step, bool driverBoxVisible)
    {
        if (driverBoxVisible || step.Blocking || step.ActionId is not null)
            return;

        HideLiveHint();
    }

    private void HideLiveHint()
    {
        if (NextStepCard is not null && NextStepCard.Visibility != Visibility.Collapsed)
            NextStepCard.Visibility = Visibility.Collapsed;

        if (LiveHintText.Visibility != Visibility.Collapsed)
        {
            LiveHintText.Visibility = Visibility.Collapsed;
            LiveHintText.Text = "";
            LiveHintAction.Visibility = Visibility.Collapsed;
            _liveHintAction = null;
        }
    }

    /// <summary>Renders one sentence plus, when the action has a button, that button. One path for both sources.</summary>
    private void ShowLiveHint(string message, string severity, string? action, bool prefixNeeded = true)
    {
        var text = !prefixNeeded
            ? message
            : severity == DiagnosticAnalyzer.High ? L10n.T("需要处理：") + message : L10n.T("注意：") + message;
        GameShortcutHint.Visibility = text == WaitingForGame && _pauseShortcut != false
            ? Visibility.Visible : Visibility.Collapsed;
        if (LiveHintText.Text != text)
            LiveHintText.Text = text;


        // The driver box above carries the same action and the same button caption. When it is on screen the card has
        // to stay hidden, or a first-time player sees two "Install driver" buttons and picks the upper one.
        var driverBoxTakesOver = DriverPromptBox is { Visibility: Visibility.Visible };

        if (NextStepCard is not null && !driverBoxTakesOver && NextStepCard.Visibility != Visibility.Visible)
            NextStepCard.Visibility = Visibility.Visible;

        if (LiveHintText.Visibility != Visibility.Visible)
            LiveHintText.Visibility = Visibility.Visible;

        // Offer the fix itself, not just advice about it.
        _liveHintAction = action;
        var label = ActionLabelFor(action);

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
        HideWhenNothingToDo(CurrentFirstStep(), DriverPromptBox is { Visibility: Visibility.Visible });
    }

    private static string? ActionLabelFor(string? action) =>
        Actions.Label(action, !(VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive))
        ?? action switch
        {
            FirstStep.InstallDriver => L10n.T("安装驱动"),
            BrowseGame => L10n.T("添加游戏"),
            PreparePen => L10n.T("安装虚拟笔驱动"),
            FirstStep.OpenAdvanced => L10n.T("打开高级设置"),
            FirstStep.PickDevice => L10n.T("重新扫描"),
            FirstStep.RestoreOsu => L10n.T("添加 osu!"),
            FirstStep.AddYourGame => L10n.T("添加上一个前台程序"),
            _ => null
        };

    private void LiveHintAction_Click(object sender, RoutedEventArgs e)
    {
        // Deliberately not recomputed here: if the state moved between rendering and clicking, the button
        // must still do what its label said.
        var action = _liveHintAction;
        _liveHintAction = null;

        switch (action)
        {
            case Actions.ResumeInput:
                if (!TouchpadControl.Enabled) ToggleEmergencyPause();
                break;

            case Actions.AutoTouchpad:
                AutoTouchpadCheck.IsChecked = true;
                FooterStatus.Text = L10n.T("已开启自动识别，请在需要使用的触摸板上单指滑动。");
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
                if (VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive)
                    InstallDriver_Click(this, new RoutedEventArgs());
                else
                    BackendCombo.SelectedValue = "tablet";
                break;

            case Actions.SwitchToVirtualPen:
                BackendCombo.SelectedValue = "vmulti";
                break;

            // The card's advice when the driver is missing is "press Install driver" - and that button was simply not
            // wired here, so the first instruction a new player follows did nothing but write a log line.
            case BrowseGame:
                BrowseApplications(_settings.WhitelistApplications);
                break;

            case PreparePen:
                if (InstallVMultiButton.IsEnabled)
                    InstallVMulti_Click(this, new RoutedEventArgs());
                else
                    AdvancedTab.IsSelected = true;
                break;

            case FirstStep.InstallDriver:
                InstallDriver_Click(this, new RoutedEventArgs());
                break;

            // The advice points at the advanced tab, so the button has to take the reader there.
            case FirstStep.OpenAdvanced:
                AdvancedTab.IsSelected = true;
                break;

            // The highest-priority card ("no Precision Touchpad found") and the whitelist card had the same problem as
            // the install button: an action id with no handler, so their buttons did nothing.
            case FirstStep.PickDevice:
                RefreshDevices();
                break;

            case FirstStep.RestoreOsu:
                foreach (var name in RecommendedSettings.Whitelist.Where(n => n.StartsWith("osu", StringComparison.OrdinalIgnoreCase)))
                    if (!_settings.WhitelistApplications.Contains(name, StringComparer.OrdinalIgnoreCase))
                        _settings.WhitelistApplications.Add(name);
                SaveSettings();
                UpdateApplicationLists();
                EvaluateActivationState();
                break;

            case FirstStep.AddYourGame:
                AddForegroundApplication(_settings.WhitelistApplications);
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

    private static string FormatVerdict(IReadOnlyList<DiagnosticFinding> findings) =>
        // The marks and the order are checked in VerdictTextTests, not by looking at the dialog.
        VerdictText.Format(findings);

    /// <summary>
    /// Renders the one-time note: a corrupt profile, a fresh install, or an install never proven to work.
    /// Re-run after a device refresh, so a first launch that found no touchpad still explains itself later.
    /// </summary>
    /// <summary>
    /// This note used to restate readiness ("已经准备好了：使用…，白名单里已有 osu!") next to the card at the top of
    /// the page that already says what to do next. Two sentences saying almost the same thing is exactly what made
    /// the first screen confusing, so the note now only appears for the two states the top card cannot express:
    /// a profile that could not be read, and a forced safe mode.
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
            FirstRunText.Text = L10n.T("配置无法读取，已使用默认值；原文件保留为 settings.json.bak。")
                + L10n.T("需要的话在「诊断」页重新选一次触摸板。");
            FirstRunText.Visibility = Visibility.Visible;
            return;
        }

        if (SettingsStore.ForceSafeMode)
        {
            FirstRunText.Text = L10n.T("安全模式：忽略了已保存的映射与点击设置，其余设置照常。");
            FirstRunText.Visibility = Visibility.Visible;
            return;
        }

        if (FirstRunText.Visibility != Visibility.Collapsed)
            FirstRunText.Visibility = Visibility.Collapsed;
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
            CompleteDiagnoseWindow(L10n.T("（提前结束）"));
            return;
        }

        _recentCapture = null;
        _lastDiagnoseFinding = null;
        DiagnoseCopyButton.Visibility = Visibility.Collapsed;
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
                _receiverRetryAfterMs = 0;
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
        UpdateTouchTestHint();

        DiagnoseResultText.Text = _receiver is null
            ? L10n.T("暂时无法读取触摸板，请先查看「开始」顶部的提示。")
            : L10n.T("请用单指在触摸板上连续画圈，30 秒后在这里查看结果。");
        DiagnoseResultText.Visibility = Visibility.Visible;
        AppLog.Write($"diagnose window started (30s), listening={_receiver is not null}");
    }

    /// <summary>
    /// How long an observation-window conclusion keeps influencing the first page and the report. Long enough to
    /// act on, short enough that a problem the user has since fixed stops colouring the badge.
    /// </summary>
    // The lifetime and the expiry rule live in DiagnoseFindingCache so both are tested.
    private static readonly TimeSpan DiagnoseFindingLifetime = DiagnoseFindingCache.Lifetime;

    /// <summary>
    /// Appends the last observation-window conclusion, if it is still recent. It used to be appended forever, so a
    /// single "no frames" window pinned the badge to "problem" even after the cause was gone.
    /// </summary>
    private List<DiagnosticFinding> WithDiagnoseFinding(IReadOnlyList<DiagnosticFinding> findings)
    {
        var combined = findings.ToList();
        if (RecentDiagnoseFinding() is { } diagnose)
            combined.Add(diagnose);

        return combined;
    }

    /// <summary>The observation-window conclusion, but only while it still describes the recent past.</summary>
    private DiagnosticFinding? RecentDiagnoseFinding() =>
        !_deviceRemoved && _diagnosedDevice == SelectedDevice && _diagnosedSession == _frameGeneration
            ? DiagnoseFindingCache.RecentMonotonic(MonotonicClock.NowMs, _lastDiagnoseAtMs, _lastDiagnoseFinding)
            : null;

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
            "problem" => (L10n.T("● 有问题"), "Accent"),
            "attention" => (L10n.T("● 需注意"), "PauseInk"),
            _ => (L10n.T("● 正常"), "StatusOkDot")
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
        UpdateTouchTestHint();

        var frames = Interlocked.Read(ref _frameCount) - _diagnoseFrameBase;
        var empty = Interlocked.Read(ref _emptyFrames) - _diagnoseEmptyBase;
        var withContact = frames - empty;

        var reportLength = SelectedDevice?.ObservedReportLength;
        var outcome = new DiagnoseWindowOutcome(
            frames,
            withContact,
            Interlocked.Read(ref _diagEmptyFrames),
            Interlocked.Read(ref _diagSingleFrames),
            Interlocked.Read(ref _diagMultiFrames),
            reportLength);

        // The wording and the verdict live in DiagnoseWindowLogic so the three outcomes can be tested without a
        // window; this method only gathers the numbers and puts the result on screen.
        var (verdict, verdictCode, verdictSeverity) = DiagnoseWindowLogic.Verdict(in outcome);

        DiagnoseResultText.Text = prefix + verdict;
        DiagnoseResultText.Visibility = Visibility.Visible;
        _diagnoseSummary = BuildDiagnoseSummary(verdict, in outcome);

        _lastDiagnoseAtUtc = DateTimeOffset.UtcNow;
        _lastDiagnoseAtMs = MonotonicClock.NowMs;
        _lastDiagnoseStats = (frames, withContact, outcome.Empty, outcome.Single, outcome.Multi, reportLength);
        // The useful next step for a window that found nothing is to share the numbers, not to rescan.
        _lastDiagnoseFinding = verdictSeverity == DiagnosticAnalyzer.Info
            ? new DiagnosticFinding(verdictSeverity, verdictCode, verdict)
            : new DiagnosticFinding(verdictSeverity, verdictCode, verdict, Actions.CopyDiagnoseSummary);
        DiagnoseCopyButton.Visibility = Visibility.Visible;
        DiagnoseCopyButton.Content = L10n.T("复制这段结论");
        AppLog.Write($"diagnose window result: frames={frames} framesWithContact={withContact} "
            + $"empty={outcome.Empty} single={outcome.Single} multi={outcome.Multi} "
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
        _diagnosedDevice = SelectedDevice;
        _diagnosedSession = _frameGeneration;
    }

    /// <summary>
    /// A few lines a user can paste into an issue without exporting anything: version, backend, mode, device,
    /// what the window measured, and the conclusion. No coordinates and no paths, like the rest of the app.
    /// </summary>
    private string BuildDiagnoseSummary(string verdict, in DiagnoseWindowOutcome outcome)
    {
        // Same identity the first page shows; the physical size lives in the descriptor string the app formats.
        var device = SelectedDevice is { } selected
            ? $"{selected.Name} [{selected.Vendor:X4}:{selected.Product:X4}]"
            : "no device selected";

        var shape = $"empty={outcome.Empty} single={outcome.Single} multi={outcome.Multi}";
        var reportLength = outcome.ReportLength?.ToString() ?? "n/a";

        return string.Join(Environment.NewLine, new[]
        {
            $"Touchpad2Tablet {typeof(App).Assembly.GetName().Version?.ToString() ?? "0.1.0"}",
            $"backend={_settings.OutputBackend} mode={_settings.ActivationMode} suspended={_sessionSuspended}",
            $"device={device}",
            $"30s window: frames={outcome.Frames} framesWithContact={outcome.WithContact} {shape} "
                + $"reportLength={reportLength}",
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
                DiagnoseCopyButton.Content = L10n.T("已复制");

            AppLog.Write("diagnose window summary copied to the clipboard");
        }
        catch (Exception ex)
        {
            // The clipboard can be locked by another process; say so instead of pretending it worked.
            if (DiagnoseCopyButton is not null)
                DiagnoseCopyButton.Content = L10n.T("复制失败，请稍后再试");

            AppLog.Write("diagnose window summary copy failed: " + LogSafeException.Describe(ex));
        }
    }

    private void Receiver_Error(Exception exception) => Receiver_Error(exception, Volatile.Read(ref _frameGeneration));

    private void Receiver_Error(Exception exception, int generation)
    {
        if (generation != Volatile.Read(ref _frameGeneration))
            return;

        _lastInputError = $"{exception.GetType().Name}: {exception.Message}";
        AppLog.Write($"input reading failed: {_lastInputError}");
        Dispatcher.BeginInvoke(new Action(() => FooterStatus.Text = L10n.T("输入读取异常：") + exception.Message));
    }

    private void Receiver_Removed() => Receiver_Removed(Volatile.Read(ref _frameGeneration));

    private void Receiver_Removed(int generation)
    {
        if (generation != Volatile.Read(ref _frameGeneration))
            return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (generation != Volatile.Read(ref _frameGeneration)) return;
            // Keep the watchdog from re-opening the same dead handle: only a device refresh clears
            // this, and that is exactly what the hint below asks for.
            // Keep the removed path until an actual alternative or the original device returns.
            _deviceRecoveryAfterUtc = DateTime.MinValue;
            _deviceRemoved = true;
            AppLog.Write("touchpad removed: capture stopped, waiting for the device to reappear");
            StopCapture();
            _receiverStartFailed = true;
            InputPreviewText.Text = L10n.T("触摸板已断开，正在自动重连；插回后再等几秒，或点「手感」页的「刷新设备」立即重试。");
            FooterStatus.Text = L10n.T("输入设备已断开，后台监听已暂停。");
            UpdateActivationStatus();
        }));
    }

    private void StopCapture()
    {
        // _tabletStartInFlight is deliberately left alone: an attach may still be running on the pool, and
        // clearing the flag here is what let a second Start() race it over the fixed USB/IP port. The async
        // completion always clears it.
        if (_diagnoseUntil is not null)
        {
            _diagnoseUntil = null;
            _diagnoseStartedSession = false;
            DiagnoseResultText.Text = L10n.T("采集已切换，请重新开始触点自检。");
            DiagnoseCopyButton.Visibility = Visibility.Collapsed;
        }
        _tabletHasPosition = false;
        Interlocked.Increment(ref _sessionGeneration);

        // The abandoned reader must stop counting as current the moment the session stops; the
        // start used to be the only place this changed, so between stop and the next successful
        // start an old reader still looked like the live one.
        lock (_frameStateLock)
        {
            Interlocked.Increment(ref _frameGeneration);
            _pendingPreview = null;
        }
        var receiver = _receiver;
        var wasCapturing = receiver is not null;
        _receiver = null;

        // Nothing below needs a periodic snapshot once the session is gone; without this the timer kept firing
        // the live-hint analysis every two seconds for the rest of the process.
        _statsTimer.Stop();
        _penProbeAtMs = 0;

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

        // The gap and slow-write numbers used to be zeroed a few lines below without ever being written, so a report
        // generated after the session ended always claimed zero. They belong on this line, before the reset.
        var sessionSummary = $"capture stop: longestGap={_longestPenGapMs}ms "
            + $"slowWrites={Interlocked.Read(ref _slowPenWrites)} raw={Math.Max(0, (receiver?.RawReportCount ?? 0) - _rawReportBase)} "
            + $"frames={Interlocked.Read(ref _frameCount)} "
            + $"single={Interlocked.Read(ref _singleFrames)} multi={Interlocked.Read(ref _multiFrames)} "
            + $"penWrites={Interlocked.Read(ref _penWrites)} "
            + $"gateSuppressed={GateCount(_mouseGate?.SuppressedCount)} gatePassed={GateCount(_mouseGate?.PassedCount)} gatePromoted={GateCount(_mouseGate?.PromotedCount)} gateAwayFromPen={GateCount(_mouseGate?.SuppressedAwayFromPen)} gatePromotedButtons={GateCount(_mouseGate?.SuppressedPromotedButton)} gateAtPen={GateCount(_mouseGate?.PassedAtPenCount)}";
        // A stop ends the session: leaving the start marker (or the last published point) in place made a
        // finished session read as live.
        _captureStartedAtUtc = null;
        _captureStartedCpuMs = null;

        // The per-session "first ..." lines have to fire again in the next session, or the second session logs nothing.
        Volatile.Write(ref _firstFrameLogged, 0);
        Volatile.Write(ref _firstContactLogged, 0);
        Volatile.Write(ref _firstWriteLogged, 0);

        // Deliberately NOT setting TouchpadControl.Enabled here. A stop is housekeeping: switching backends, refreshing
        // devices or losing focus all stop capture, and none of them is the player asking to undo the emergency brake.
        // Forcing the flag on meant "paused" quietly became "running" the next time the game came to the front.
        Volatile.Write(ref _lastPenWriteTick, 0);
        _longestPenGapMs = 0;
        Interlocked.Exchange(ref _slowPenWrites, 0);
        _lastPublished.Reset();

        var stoppedCleanly = true;
        try
        {
            receiver?.Dispose();
            stoppedCleanly = receiver?.DisposedCleanly ?? true;
            _lastStopWasClean = stoppedCleanly;
        }
        catch (Exception ex)
        {
            AppLog.Write("receiver dispose failed: " + LogSafeException.Describe(ex));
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
            // Disposing the reader can race its own thread; the thread is already being torn down.
            catch { }
        }

        ClearTouchDots();
        if (wasCapturing)
            AppLog.Write(sessionSummary);
        if (wasCapturing && InputPreviewText is not null)
            InputPreviewText.Text = L10n.T("后台输入监听已停止。");
        if (ServiceStatusText is not null && !_serviceActive)
            ServiceStatusText.Text = IdleServiceHint();

        // The card describes the mounted device, so it must follow the capture state; before this it
        // only refreshed at startup and on the manual refresh button.
        if (wasCapturing)
            RefreshVMultiStatus();
    }

    private void RefreshVMulti_Click(object sender, RoutedEventArgs e)
    {
        _vmultiAutoRetries = 0;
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
            if (_preparingPen || _preparingTablet || PenRetryBlocked)
                return;
            _setup.PenFailure = null;
            _preparingPen = true;
            UpdateDriverPrompt();
            UpdateLiveHint();
            await PrepareVirtualPenAsync();
        }
        catch (Exception ex)
        {
            // async void means there is no caller to restore the controls.
            _preparingPen = false;
            InstallVMultiButton.IsEnabled = !_penInstalled && !PenRetryBlocked && !_penConflict;
            RefreshVMultiButton.IsEnabled = true;
            FooterStatus.Text = LogSafeException.Describe(ex);
        }
    }

    private async Task PrepareVirtualPenAsync()
    {
        try
        {
            InstallVMultiButton.IsEnabled = false;
            RefreshVMultiButton.IsEnabled = false;
            VMultiStatusText.Text = L10n.T("正在准备 VMulti 驱动…");
            VMultiDetailText.Text = L10n.T("正在下载官方驱动包、校验 SHA-256 和 Microsoft 驱动目录签名。");
            FooterStatus.Text = L10n.T("正在准备 VMulti 驱动安装。");

            try
            {
                var result = await VMultiDriverManager.DownloadAndInstallAsync(allowServiceConflict: false);
                _penReady = result.IsReady;
                _setup.PenFailure = result.Failure;
                if (result.Failure is { Problem: not SetupProblem.Reboot })
                {
                    VMultiStatusText.Text = L10n.T("虚拟笔安装未完成");
                    VMultiDetailText.Text = FooterStatus.Text = result.Message;
                    return;
                }
                if (result.IsReady) _vmultiReconnectRequired = false;
                UpdateLiveHint();
                VMultiStatusText.Text = result.IsReady ? L10n.T("兼容 VMulti 已就绪") : L10n.T("驱动已安装，等待 Windows 重新枚举");
                VMultiDetailText.Text = result.Message;

                if (result.Failure?.Problem == SetupProblem.Reboot)
                {
                    System.Windows.MessageBox.Show(this, result.Message, L10n.T("VMulti 驱动安装"), MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else if (_serviceActive)
                {
                    StopCapture();
                    _receiverStartFailed = false;
                    StartBackgroundCapture();
                }

                FooterStatus.Text = result.Message;
            }
            catch (OperationCanceledException ex) when (ex.InnerException is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 })
            {
                VMultiStatusText.Text = L10n.T("已取消驱动安装");
                VMultiDetailText.Text = ex.Message;
                FooterStatus.Text = ex.Message;
            }
            catch (Exception ex)
            {
                _setup.PenFailure = DriverSetup.FromException(true, ex);
                VMultiStatusText.Text = L10n.T("虚拟笔安装未完成");
                VMultiDetailText.Text = FooterStatus.Text = _setup.PenFailure.Advice;
            }
            finally
            {
                RefreshVMultiStatus();
                InstallVMultiButton.IsEnabled = !_penInstalled && !PenRetryBlocked && !_penConflict;
                RefreshVMultiButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            // async void means there is no caller to observe the fault: an unhandled exception here would
            // take the whole process down mid-install. Report it instead.
            AppLog.Write("InstallVMulti_Click failed: " + LogSafeException.Describe(ex));
            FooterStatus.Text = L10n.F($"安装出错：{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            _preparingPen = false;
            UpdateDriverPrompt();
            UpdateLiveHint();
        }
    }

    private bool _vmultiStatusInFlight;
    private bool _preparePenOnLaunch = Environment.GetCommandLineArgs().Contains("--prepare-pen");
    private bool _penConflict;
    private bool _penInstalled;
    private bool _preparingPen;
    private bool _preparingTablet;
    private bool _tabletInstallPending;
    private bool _recheckingTablet;
    private readonly DriverSetupState _setup = new();
    private bool PenRetryBlocked => _setup.PenFailure?.CanRetryPen == false;

    private DriverNeeds? WaitingDriverNeeds => _settings.AutomaticGameOutput && !_serviceActive
        && _settings.ActivationMode == ActivationPolicy.Whitelist
            ? Routing.Drivers
            : null;

    private bool AlsoPreparePen => _penReady == false
        && !_penInstalled && !PenRetryBlocked && !_penConflict && !_preparingPen && SelectedDevice is not null
        && WaitingDriverNeeds is { Pen: true };

    /// <summary>
    /// Refreshes the driver card. The probe enumerates HID devices, so it runs on the thread pool and the
    /// result is applied back on the UI thread; doing it inline froze the window whenever a game was
    /// entered or left.
    /// </summary>
    private void RefreshVMultiStatus(bool recover = false)
    {
        if (_vmultiStatusInFlight)
            return;

        var generation = Volatile.Read(ref _frameGeneration);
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
                if (recover && status.IsReady && generation == Volatile.Read(ref _frameGeneration)
                    && CanPublish && _receiver != null && _vmultiOutput == null && _tablet == null
                    && _diagnoseUntil == null && !_preparingPen && !_tabletStartInFlight)
                {
                    _vmultiAutoRetries = 0;
                    _vmultiReconnectRequired = false;
                    _receiverRetryAfterMs = 0;
                    StopCapture();
                    StartBackgroundCapture();
                    UpdateActivationStatus();
                }
                if (_preparePenOnLaunch && !_preparingPen && SelectedDevice is not null)
                {
                    _preparePenOnLaunch = false;
                    if (!SettingsStore.ForceSafeMode
                        && !status.IsInstalled && !status.HasServiceConflict && !status.IsReady)
                        InstallVMulti_Click(this, new RoutedEventArgs());
                }
                UpdateLiveHint();
            }));
        });
    }

    private void ApplyVMultiStatus(VMultiDriverStatus status)
    {

        _penConflict = status.HasServiceConflict;
        _penInstalled = status.IsInstalled;
        _penReady = status.IsReady || _vmultiOutput is not null;
        if (_penReady == true) _setup.PenFailure = null;
        // When the virtual tablet owns the pen, this card must describe that device instead of
        // claiming a live VMulti channel: the two backends are mutually exclusive and users read
        // this panel to know what is actually mounted.
        if (_tablet is { IsRunning: true } tablet)
        {
            VMultiStatusText.Text = L10n.T("虚拟数位板已连上");
            VMultiDetailText.Text = tablet.Detail + L10n.T(" VMulti 作为备用输出方式保留，切回后此处会显示它的状态。");
            InstallVMultiButton.IsEnabled = false;
            return;
        }

        if (_vmultiOutput is not null)
        {
            VMultiStatusText.Text = L10n.T("兼容 VMulti 已连接");
            VMultiDetailText.Text = L10n.T("虚拟笔控制通道已打开。触摸板单指接触会发送绝对坐标笔输入；当前不模拟真实压感。");
            InstallVMultiButton.IsEnabled = false;
            return;
        }

        if (PenRetryBlocked && !_penConflict)
        {
            VMultiStatusText.Text = _setup.PenFailure!.Problem == SetupProblem.Reboot
                ? L10n.T("驱动已安装，等待 Windows 重新枚举") : L10n.T("虚拟笔安装未完成");
            VMultiDetailText.Text = _setup.PenFailure.Advice;
            InstallVMultiButton.IsEnabled = false;
            return;
        }

        if (_vmultiReconnectRequired)
        {
            VMultiStatusText.Text = L10n.T("虚拟笔输出需要重新连接");
            VMultiDetailText.Text = L10n.T("上一次输出发生错误。请检查驱动后点击“刷新并重连”。");
        }
        else
        {
            VMultiStatusText.Text = status.Title;
            VMultiDetailText.Text = status.Detail;
        }

        InstallVMultiButton.IsEnabled = !status.IsInstalled && !status.HasServiceConflict && !_preparingPen;
    }

    private void GenerateReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.GetCurrentProcess();

            // The mapping lives in ReportRuntimeFactory so the two pieces of arithmetic in it (session seconds,
            // session CPU) are testable. This method only gathers the numbers.
            var snapshot = new RuntimeSnapshot
            {
                Capturing = _receiver is not null,
                OutputBackend = PreferredBackend,
                TabletRunning = _tablet is { IsRunning: true },
                SelectedDeviceName = SelectedDevice?.Name ?? "none",
                DeviceCount = _devices.Count,
                VMultiConnected = _vmultiOutput is not null,
                HotkeyAvailable = _pauseShortcut ?? true,
                // When this window is in front the live value is null; the report has to fall back like the window
                // does, or it says "前台未知" next to a visible name.
                ForegroundApplication = (_foregroundApplication ?? _lastExternalForegroundApplication)?.ProcessName,
                MonitorCount = MonitorLists().Count,
                DeviceRemoved = _deviceRemoved,
                Frames = Interlocked.Read(ref _frameCount),
                FramesWithNoContacts = Interlocked.Read(ref _emptyFrames),
                SingleFrames = Interlocked.Read(ref _singleFrames),
                MultiFrames = Interlocked.Read(ref _multiFrames),
                PenWrites = Interlocked.Read(ref _penWrites),
                GateSuppressed = _mouseGate?.SuppressedCount ?? -1,
                GatePassed = _mouseGate?.PassedCount ?? -1,
                GatePromoted = _mouseGate?.PromotedCount ?? -1,
                GateInstalled = _mouseGate is not null,
                LastInputError = _lastInputError,
                CaptureStartedAtUtc = _captureStartedAtUtc,
                ReceiverStartupError = _lastReceiverError,
                ServiceActive = _serviceActive,
                TestListening = _testListening,
                EmergencyPaused = !TouchpadControl.Enabled,
                ReceiverAlive = _receiver is not null,
                ActivationLatencyMs = _activationLatencyMs,
                DeactivationLatencyMs = _deactivationLatencyMs,
                SessionGeneration = _lastPublished.Generation,
                EffectiveBackend = EffectiveBackend,
                LongestPenGapMs = _longestPenGapMs,
                SlowPenWrites = Interlocked.Read(ref _slowPenWrites),
                ProcessCpuMs = process.TotalProcessorTime.TotalMilliseconds,
                SessionStartCpuMs = _captureStartedCpuMs,
                ThreadCount = process.Threads.Count,
                HandleCount = process.HandleCount,
                WorkingSetMb = Math.Round(process.WorkingSet64 / 1048576d, 1),
                PrivateMb = Math.Round(process.PrivateMemorySize64 / 1048576d, 1)
            };

            var runtime = ReportRuntimeFactory.Build(snapshot, _lastPublished.Read());

            var verdict = WithDiagnoseFinding(DiagnosticAnalyzer.Analyze(BuildLiveFacts(
                sampleStale: runtime.Published is { } sample && sample.SessionGeneration != runtime.SessionGeneration)));

            // Only while it is still recent: an expired conclusion must not keep a report "problem".
            var diagnose = RecentDiagnoseFinding() is { } diagnoseFinding && _lastDiagnoseAtUtc is { } diagnoseAt
                ? new DiagnosticDiagnoseSample(diagnoseAt, diagnoseFinding.Severity, diagnoseFinding.Code,
                    diagnoseFinding.Message, _lastDiagnoseStats.Frames, _lastDiagnoseStats.WithContact,
                    _lastDiagnoseStats.Empty, _lastDiagnoseStats.Single, _lastDiagnoseStats.Multi,
                    _lastDiagnoseStats.ReportLength)
                : null;

            // Clear first: if generation throws below, "复制报告" and "提交" must not fall back to an older file
            // and present it as the report from this click.
            _reportJson = null;
            _reportPath = null;
            ReportPreview.Text = "";

            var assembly = DiagnosticReportAssembler.Assemble(_settings, _devices, runtime,
                _receiver?.FirstRawReport, _receiver?.FirstContactReport, verdict, diagnose);

            _reportJson = assembly.Json;
            _reportPath = assembly.FilePath;
            // The preview is built by the assembler from the same verdict, so it cannot drift from the file.
            ReportPreview.Text = assembly.Preview;
            FooterStatus.Text = assembly.StatusLine;
        }
        catch (Exception ex)
        {
            FooterStatus.Text = L10n.T("生成诊断报告失败：") + ex.Message;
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
                FooterStatus.Text = L10n.T("诊断报告已复制到剪贴板。");
            }
            catch (Exception ex)
            {
                // Another process can hold the clipboard open; that must not take the app down.
                FooterStatus.Text = L10n.T("剪贴板被占用，复制失败：") + ex.Message;
            }
        }
    }

    private (long Time, TouchpadDevice? Device, DiagnosticFacts Facts, bool Repair)? _recentCapture;

    private sealed record GameChoice(string Key, string Label, string Entry);
    private bool _syncingGameOutput;
    private void Games_Loaded(object sender, RoutedEventArgs e)
    {
        var selected = GameSelector.SelectedValue as string;
        var choices = new Dictionary<string, GameChoice>
        {
            ["osu-stable"] = new("osu-stable", "osu! stable", "osu! stable"),
            ["osu-lazer"] = new("osu-lazer", "osu! lazer", "osu! lazer"),
            ["estella"] = new("estella", "Estella", "Estella"),
            ["inari"] = new("inari", "INARI", "INARI")
        };
        var entries = _settings.WhitelistApplications;
        var profiles = entries.Concat(RecommendedSettings.RememberedPaths(entries, _settings.GameOutputs))
            .DistinctBy(RecommendedSettings.ProfileKey);
        foreach (var (entry, label) in GameLabels.ForEntries(profiles))
        {
            var key = RecommendedSettings.ProfileKey(entry);
            if (string.IsNullOrEmpty(key) || choices.ContainsKey(key)) continue;
            choices.Add(key, new(key, label, entry));
        }
        GameSelector.ItemsSource = choices.Values;
        GameSelector.SelectedValue = choices.ContainsKey(selected ?? "") ? selected : "osu-stable";
        SyncGameOutput();
    }

    private void GameSelection_Changed(object sender, SelectionChangedEventArgs e) => SyncGameOutput();

    private void SyncGameOutput()
    {
        if (GameSelector.SelectedItem is not GameChoice choice)
            return;
        _syncingGameOutput = true;
        try
        {
            var key = choice.Key;
            var game = ActivationPolicy.LooksLikePath(key)
                ? RecommendedSettings.GameKey(Path.GetFileName(key), key, _editions) : key;
            GameHelpText.Text = game switch
            {
                "estella" when !_estellaTablet => L10n.T("在 Estella 里开启内置数位板，再切回游戏。原始鼠标输入可以保留。"),
                "estella" => L10n.T("已检测到 Estella 的内置数位板。建议使用虚拟数位板。若显示继承，请同时检查 Estella 的通用设置。"),
                "osu-lazer" => L10n.T("切回 osu! lazer，在游戏设置的「输入 → Tablet」确认设备是否出现。"),
                "osu-stable" or "inari" => L10n.T("推荐用虚拟笔。进入游戏后用手指瞄准，用键盘击打。"),
                _ => L10n.T("切回游戏验证定位。若光标不跟手，请点右下角「提交问题」。")
            };
            GameHelpText.Visibility = Visibility.Visible;
            var parent = game == key ? null : RecommendedSettings.ResolveOverride(game, null, _settings.GameOutputs);
            var pen = RecommendedSettings.UsesPen(game, parent, _estellaTablet);
            GameAuto.Content = (parent == null ? L10n.T("推荐 · ") : L10n.T("继承 · ")) + (pen ? L10n.T("虚拟笔") : L10n.T("虚拟数位板"));
            GameOutput.SelectedValue = _settings.GameOutputs.TryGetValue(key, out var value)
                && value is "tablet" or "vmulti" ? value : "auto";
        }
        finally { _syncingGameOutput = false; }
    }

    private void GameOutput_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _syncingGameOutput || GameSelector.SelectedItem is not GameChoice choice
            || GameOutput.SelectedValue is not string value)
            return;
        var key = choice.Key;
        if (value == "auto")
            _settings.GameOutputs.Remove(key);
        else
            _settings.GameOutputs[key] = value;
        _routing = null;
        _recentCapture = null;
        BackendCombo.SelectedValue = "auto";
        SaveSettings();
        EvaluateActivationState();
        FooterStatus.Text = L10n.F($"已保存 {choice.Label} 的输出方式，切回游戏时自动应用。");
    }

    private void Modes_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var modes = (System.Windows.Controls.Primitives.UniformGrid)sender;
        var count = e.NewSize.Width < 780 ? 2 : 4;
        modes.Columns = count;
        for (var i = 0; i < modes.Children.Count; i++)
            ((FrameworkElement)modes.Children[i]).Margin = new Thickness(0, 0,
                (i + 1) % count == 0 ? 0 : 10, i < modes.Children.Count - count ? 10 : 0);
    }

    private void Columns_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var grid = (Grid)sender;
        if (grid.Children.Count != 2 || grid.ColumnDefinitions.Count != 3)
            return;
        if (grid.RowDefinitions.Count == 0)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }
        var stacked = e.NewSize.Width < 890;
        var right = (FrameworkElement)grid.Children[1];
        Grid.SetColumnSpan(grid.Children[0], stacked ? 3 : 1);
        Grid.SetColumn(right, stacked ? 0 : 2);
        Grid.SetRow(right, stacked ? 1 : 0);
        Grid.SetColumnSpan(right, stacked ? 3 : 1);
        right.Margin = stacked ? new Thickness(0, 14, 0, 0) : new Thickness(0);
    }

    private void ManageGames_Click(object sender, RoutedEventArgs e) => GamesTab.IsSelected = true;

    private void SubmitReport_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var facts = BuildLiveFacts();
            var repair = VirtualTabletBackend.DriverUnresponsive;
            var previous = false;
            if (_recentCapture is { } last && Environment.TickCount64 - last.Time < 120_000
                && last.Device == SelectedDevice && IssueDraft.CanUsePrevious(facts, last.Facts, _settings.AutomaticGameOutput,
                    leavingGame: _pendingDeactivationMs != 0))
            {
                facts = last.Facts;
                repair = last.Repair;
                previous = true;
            }
            if (_setup.ForDraft(facts) is { } failure)
            {
                var draft = failure.IssueUrl(typeof(MainWindow).Assembly.GetName().Version ?? new Version(0, 0),
                    Environment.OSVersion.Version.Build);
                Process.Start(new ProcessStartInfo(draft) { UseShellExecute = true });
                FooterStatus.Text = L10n.T("已打开驱动问题草稿。请补充操作和现象，核对后提交。");
                return;
            }
            var code = IssueDraft.Diagnosis(facts, previous ? null : RecentDiagnoseFinding());
            var url = ReportSubmissionService.BuildIssueUrl(SelectedDevice, facts, previous, repair, code);
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            FooterStatus.Text = L10n.T("已打开 GitHub 草稿。请补充游戏、操作和现象，核对后提交。");
        }
        catch (Exception ex)
        {
            FooterStatus.Text = L10n.T("无法打开 GitHub 草稿：") + LogSafeException.Describe(ex);
        }
    }

    /// <summary>
    /// The documentation sends players to the log folder; until now the only way to get there was to open the report
    /// folder and go up one level.
    /// </summary>
    private void OpenLogFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var folder = AppLog.LogDirectory;
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppLog.Write("open log folder failed: " + LogSafeException.Describe(ex));
            FooterStatus.Text = L10n.T("打不开日志目录：") + LogSafeException.Describe(ex);
        }
    }

    private void OpenReportFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = _reportPath is not null
            ? Path.GetDirectoryName(_reportPath)
            : DiagnosticReportService.ReportDirectory;

        try
        {
            Directory.CreateDirectory(folder!);
            Process.Start(new ProcessStartInfo(folder!) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            // Explorer can refuse; the folder is still reachable by hand, so say where it is.
            FooterStatus.Text = L10n.F($"无法打开报告目录（{ex.Message}）。路径：{folder}");
        }
    }

    private void ShowFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplication()
    {
        // Only ask while it would actually cost the player something: quitting during play ends the pen
        // mid-song, and the menu item is one small click away from "打开".
        if (_serviceActive && !ConfirmQuitWhileCapturing())
            return;

        _allowExit = true;
        Close();
    }

    private bool ConfirmQuitWhileCapturing() =>
        System.Windows.MessageBox.Show(
            this,
            L10n.T("现在正在输出笔输入。退出后触摸板会恢复系统原生行为，游戏中会立刻失去笔。\n\n确定退出？"),
            "Touchpad2Tablet",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No) == MessageBoxResult.Yes;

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
                CheckUpdatesButton.Content = L10n.T("正在检查…");
            }

            FooterStatus.Text = L10n.T("正在检查更新…");
            var result = await UpdateChecker.CheckAsync(CancellationToken.None);

            if (result.Error is not null)
            {
                FooterStatus.Text = L10n.T("检查更新失败：") + result.Error;
                AppLog.Write("update check failed: " + result.Error);
                if (trayInitiated)
                    ShowTrayMessage(L10n.T("检查更新失败"), result.Error);

                return;
            }

            if (!result.HasNewer)
            {
                FooterStatus.Text = L10n.F($"已是最新版本（{UpdateChecker.CurrentVersionString}）。");
                if (trayInitiated)
                    ShowTrayMessage(L10n.T("已是最新版本"), L10n.F($"当前 {UpdateChecker.CurrentVersionString}。"));

                return;
            }

            FooterStatus.Text = L10n.F($"发现新版本 {result.Tag}（当前 {UpdateChecker.CurrentVersionString}）。");
            AppLog.Write($"update available: {result.Tag} (running {UpdateChecker.CurrentVersionString})");

            var answer = System.Windows.MessageBox.Show(
                L10n.F($"发现新版本 {result.Tag}（当前 {UpdateChecker.CurrentVersionString}）。要打开下载页吗？"),
                L10n.T("检查更新"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (answer == MessageBoxResult.Yes && result.Url is { Length: > 0 } url)
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            FooterStatus.Text = L10n.T("检查更新失败：") + ex.Message;
            AppLog.Write("update check threw: " + LogSafeException.Describe(ex));
        }
        finally
        {
            _updateCheckRunning = false;
            if (CheckUpdatesButton is not null)
            {
                CheckUpdatesButton.IsEnabled = true;
                CheckUpdatesButton.Content = L10n.T("检查更新");
            }
        }
    }

    private void CheckUpdates_Click(object sender, RoutedEventArgs e) => _ = CheckForUpdatesAsync(trayInitiated: false);

    /// <summary>
    /// Shows the "one more step" card only while the virtual tablet is selected and its driver is missing,
    /// so a fresh machine is never left silently producing nothing.
    /// </summary>
    /// <summary>
    /// The single answer to "what should this player do next", shared by every prompt on the first screen.
    /// </summary>
    private const string BrowseGame = "browse-game";
    private const string PreparePen = "prepare-pen";

    private string IdleServiceHint() => _settings.ActivationMode switch
    {
        ActivationPolicy.AlwaysOff => L10n.T("已选择总是关闭。要在游戏里定位，请到「开始」选择程序白名单。"),
        ActivationPolicy.Whitelist when _settings.WhitelistApplications.Count == 0 => L10n.T("请先到「开始」点「添加游戏」。"),
        ActivationPolicy.Whitelist when _foregroundIsSelf => L10n.T("你正看着这个窗口，所以按设计暂停了。切到名单中的游戏即可定位。"),
        ActivationPolicy.Whitelist => L10n.T("没有读到前台程序，或前台不在白名单里。请切到游戏或到「开始」点「添加游戏」。"),
        ActivationPolicy.Blacklist => L10n.T("黑名单中的程序会暂停定位。请到「游戏名单」核对黑名单。"),
        _ => L10n.T("当前未采集。请回到「开始」查看状态。")
    };

    private static readonly string WaitingForGame = L10n.T("进入游戏，手指点在触摸板哪里，光标就移到屏幕对应的位置。");

    private FirstStepAdvice CurrentFirstStep()
    {
        if (!TouchpadControl.Enabled)
            return new FirstStepAdvice(L10n.T("已临时关闭定位，恢复后将沿用之前的模式。"), Actions.ResumeInput, L10n.T("恢复定位"), true);
        var step = ChooseFirstStep();
        if (_settings.ActivationMode == ActivationPolicy.Whitelist && _settings.WhitelistApplications.Count == 0
            && (!step.Blocking || step.ActionId == FirstStep.RestoreOsu))
            return new FirstStepAdvice(L10n.T("游戏名单为空。选择要使用触摸板定位的游戏。"), BrowseGame, L10n.T("添加游戏"), true);
        if (step.ActionId == FirstStep.RestoreOsu && _settings.WhitelistApplications.Count > 0)
            step = new FirstStepAdvice(L10n.T("打开名单中的游戏即可定位。"), null, null, false);
        if (!step.Blocking && !_serviceActive && !_testListening && TouchpadControl.Enabled
            && _settings.ActivationMode == ActivationPolicy.Whitelist && _settings.WhitelistApplications.Count > 0)
            step = new FirstStepAdvice(WaitingForGame, null, null, false);
        if (!step.Blocking && !_serviceActive && !_testListening && _recentCapture is { } recent
            && recent.Device == SelectedDevice && recent.Facts.ActivationMode == _settings.ActivationMode
            && Environment.TickCount64 - recent.Time < 120_000 && TouchpadControl.Enabled)
        {
            var hint = FirstStep.LastGameHint(recent.Facts, _estellaTablet);
            step = new FirstStepAdvice(hint, null, null, false);
        }
        if (SelectedDevice is not null && !_deviceRemoved && _penReady == false && _vmultiOutput is null
            && (PreferredBackend == "vmulti" || WaitingDriverNeeds is { Pen: true })
            && step.ActionId != FirstStep.InstallDriver)
        {
            if (_preparingPen)
                return new FirstStepAdvice(L10n.T("正在准备游戏所需的虚拟笔，请等待 Windows 授权提示。"), null, null, true);
            if (_penConflict)
                return new FirstStepAdvice(L10n.T("检测到其他数位板驱动，已保留原驱动。虚拟笔不可用，可在下方提交问题。"), null, null, true);
            if (PenRetryBlocked)
                return new FirstStepAdvice(_setup.PenFailure!.Advice, null, null, true);
            if (_penInstalled)
                return new FirstStepAdvice(L10n.T("虚拟笔尚未就绪。请保存工作并重启电脑，仍有问题可在下方提交。"), null, null, true);
            if (_setup.PenFailure is { } failure)
                return new FirstStepAdvice(failure.Advice, PreparePen, L10n.T("重试安装虚拟笔"), true);
            return new FirstStepAdvice(L10n.T("名单中有游戏使用虚拟笔。安装虚拟笔驱动需要 Windows 管理员授权。"),
                PreparePen, L10n.T("安装虚拟笔驱动"), true);
        }
        return step;
    }

    private bool NeedsTabletDriverHere() => WaitingDriverNeeds?.Tablet ?? true;

    private FirstStepAdvice ChooseFirstStep() => FirstStep.Choose(
        driverMissing: PreferredBackend == "vmulti" ? _penReady == false && _vmultiOutput is null
            : NeedsTabletDriverHere() && (VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive),
        backendIsTablet: string.Equals(PreferredBackend, "tablet", StringComparison.OrdinalIgnoreCase),
        deviceSelected: SelectedDevice is not null,
        enumerationRan: _devicesEnumerated,
        capturing: _serviceActive && _receiver is not null,
        outputLive: _tablet is { IsRunning: true } || _vmultiOutput is not null,
        foregroundApplication: (_settings.AutomaticGameOutput ? _foregroundApplication : _foregroundApplication ?? _lastExternalForegroundApplication)?.ProcessName,
        editions: _editions,
        foregroundPath: (_foregroundApplication ?? _lastExternalForegroundApplication)?.ExecutablePath,
        modeAllowsActivation: ActivationPolicy.Normalize(_settings.ActivationMode) is not ("AlwaysOff" or "Blacklist"),
        activationModeLabel: DescribeActivationMode(),
        foregroundIsSelf: _foregroundIsSelf,
        deviceRemoved: _deviceRemoved,
        osuInWhitelist: _settings.WhitelistApplications.Any(entry =>
            entry?.Contains("osu!", StringComparison.OrdinalIgnoreCase) == true),
        tipDownOnContact: _settings.TipDownOnContact,
        foregroundMatchesRules: _foregroundApplication is not null
            && ForegroundRoute.Active);

    private void UpdateDriverPrompt()
    {
        if (DriverPromptBox is null)
            return;


        // Only a blocking first step is shown in this box. The same decision drives the first-run note below it,
        // so the two cannot ask for different things.
        var step = CurrentFirstStep();
        var promptShown = step.Blocking && step.ActionId == FirstStep.InstallDriver;

        if (promptShown)
        {
            bool repair = VirtualTabletBackend.DriverUnresponsive;
            var both = AlsoPreparePen;
            var failure = _setup.TabletFailure;
            DriverPromptTitle.Text = _preparingTablet ? L10n.T("正在准备虚拟数位板") : _preparingPen ? L10n.T("正在准备虚拟笔")
                : both ? L10n.T("为名单中的游戏准备驱动") : repair ? L10n.T("虚拟数位板驱动无响应") : L10n.T("准备虚拟数位板");
            DriverPromptDetail.Text = failure?.Advice ?? (_preparingTablet || _preparingPen ? L10n.T("请等待 Windows 授权提示和驱动检查完成。")
                : both ? L10n.T("将依次准备虚拟数位板和虚拟笔。Windows 可能会请求两次管理员授权。")
                : L10n.T("需要 Windows 管理员授权。完成后将自动检查驱动是否响应。"));
            if (_tabletInstallPending)
            {
                DriverPromptTitle.Text = L10n.T("正在等待安装程序退出");
                DriverPromptDetail.Text = L10n.T("安装时间较长。可以重新检查驱动，当前安装结束前不会重复请求授权。");
            }
            InstallDriverButton.IsEnabled = !_preparingTablet && !_preparingPen && !_recheckingTablet && failure?.Problem != SetupProblem.Reboot;
            InstallDriverButton.Content = _recheckingTablet ? L10n.T("检查中…") : _tabletInstallPending ? L10n.T("重新检查")
                : _preparingTablet || _preparingPen ? L10n.T("准备中…") : repair && !both ? L10n.T("修复驱动") : L10n.T("安装驱动");
        }
        DriverPromptBox.Visibility = promptShown ? Visibility.Visible : Visibility.Collapsed;

        // The step card above says the same thing with a second button of the same name. Two cards and two
        // "安装驱动" buttons in a row reads like two different steps, so only one of them may be on screen.
        if (NextStepCard is not null)
        {
            NextStepCard.Visibility = promptShown ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>
    /// Runs the shipped driver installer with elevation. The app itself never installs a kernel driver; it
    /// only starts the script that does, and reports what happened.
    /// </summary>
    private async void InstallDriver_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_preparingTablet || _preparingPen || _setup.TabletFailure?.Problem == SetupProblem.Reboot) return;
            if (_recheckingTablet) return;
            if (_tabletInstallPending)
            {
                _recheckingTablet = true;
                try
                {
                    UpdateDriverPrompt();
                    VirtualTabletBackend.ForgetClientPath();
                    var ready = await Task.Run(() => VirtualTabletBackend.TryCheckDriver(out _));
                    if (!_tabletInstallPending) return;
                    if (ready)
                    {
                        VirtualTabletBackend.ClearDriverVerdict();
                        _setup.TabletFailure = null;
                        _effectiveBackendOverride = null;
                        NotifyBackendOverrideChanged();
                        UpdateActivationStatus();
                    }
                    FooterStatus.Text = ready ? L10n.T("虚拟数位板已响应。") : L10n.T("驱动仍未响应，请等待安装结束。");
                }
                finally
                {
                    _recheckingTablet = false;
                    UpdateDriverPrompt();
                    UpdateLiveHint();
                }
                return;
            }
            var both = sender == InstallDriverButton && AlsoPreparePen;
            _setup.TabletFailure = null;
            var script = Path.Combine(AppContext.BaseDirectory, "tools", "install-virtual-tablet.ps1");
            if (!File.Exists(script))
            {
                _setup.TabletFailure = new(false, SetupProblem.Package);
                UpdateDriverPrompt();
                FooterStatus.Text = L10n.T("找不到安装脚本。请完整解压发布包后重试。");
                return;
            }

            _preparingTablet = true;
            UpdateDriverPrompt();
            InstallDriverButton.IsEnabled = false;
            InstallDriverButton.Content = L10n.T("正在安装…");
            try
            {
                // RunAs is what makes Windows show the UAC prompt: driver installation always needs an
                // administrator, and the app itself must not be running elevated.
                // The driver's files are there but it did not answer: this is a repair, and the script needs to know
                // that, or it decides everything is fine and exits without doing anything.
                var repair = VirtualTabletBackend.DriverUnresponsive ? " -Repair" : string.Empty;
                using var reviewedScript = GameDriverSetup.OpenReviewedScript(script);
                var startInfo = new ProcessStartInfo(GameDriverSetup.PowerShellPath,
                    $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\"{repair}")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                };

                // The full path carries the user name when the app runs from a user folder.
                AppLog.Write("driver install started: " + Path.GetFileName(script));
                using var process = Process.Start(startInfo);
                if (process is null)
                {
                    _setup.TabletFailure = new(false, SetupProblem.Installer);
                    FooterStatus.Text = _setup.TabletFailure.Advice;
                    return;
                }

                var completion = process.WaitForExitAsync();
                if (await Task.WhenAny(completion, Task.Delay(240_000)) != completion)
                {
                    // Keep observing the original process, but release unrelated pen preparation.
                    // A late completion must not trigger another elevation prompt.
                    both = false;
                    _preparingTablet = false;
                    _tabletInstallPending = true;
                    _setup.TabletFailure = new(false, SetupProblem.Timeout);
                    UpdateDriverPrompt();
                }
                await completion;
                _tabletInstallPending = false;
                _preparingTablet = true;
                _setup.TabletFailure = null;
                VirtualTabletBackend.ForgetClientPath();
                if (process.ExitCode != 0)
                {
                    VirtualTabletBackend.MarkInstallIncomplete();
                    _setup.TabletFailure = DriverSetup.FromTabletExit(process.ExitCode);
                    FooterStatus.Text = process.ExitCode == 3010
                        ? L10n.T("请保存工作并重启电脑，随后重新打开应用检查驱动。")
                        : L10n.F($"未能确认驱动可用（安装返回 {process.ExitCode}）。请重试或提交问题。");
                    AppLog.Write($"driver install not verified: exit={process.ExitCode}");
                    return;
                }

                if (!await Task.Run(VirtualTabletBackend.VerifyInstallation))
                {
                    _setup.TabletFailure = new(false, SetupProblem.Unresponsive);
                    FooterStatus.Text = _setup.TabletFailure.Advice;
                    return;
                }
                VirtualTabletBackend.ClearDriverVerdict();
                _effectiveBackendOverride = null;
                NotifyBackendOverrideChanged();
                FooterStatus.Text = L10n.T("虚拟数位板已就绪。切回游戏，用单指试试定位。");
                AppLog.Write("driver install finished: driver responded");

                UpdateDriverPrompt();
                UpdateChecklist(force: true);
                UpdateActivationStatus();
                if (both && AlsoPreparePen)
                {
                    _preparingTablet = false;
                    InstallVMulti_Click(this, new RoutedEventArgs());
                }
            }
            catch (Exception ex)
            {
                if (ex is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 })
                    _setup.TabletFailure = DriverSetup.FromException(false, ex);
                // 1223 is the user pressing "No" on the UAC prompt: not an error worth shouting about.
                FooterStatus.Text = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 }
                    ? L10n.T("已取消安装（需要管理员授权才能装驱动）。")
                    : L10n.T("安装驱动失败：") + ex.Message;
                AppLog.Write("driver install failed: " + LogSafeException.Describe(ex));
            }
            finally
            {
                _tabletInstallPending = false;
                _preparingTablet = false;
                UpdateBackendDetail();
                UpdateDriverPrompt();
                UpdateLiveHint();
            }
        }
        catch (Exception ex)
        {
            // async void means there is no caller to observe the fault: an unhandled exception here would
            // take the whole process down mid-install. Report it instead.
            AppLog.Write("InstallDriver_Click failed: " + LogSafeException.Describe(ex));
            FooterStatus.Text = L10n.F($"安装出错：{ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>Chinese name of an activation mode, for sentences that would otherwise show the raw enum.</summary>
    private static string ActivationModeLabel(string? mode) => ActivationPolicy.Normalize(mode) switch
    {
        ActivationPolicy.AlwaysOn => L10n.T("总是开启"),
        ActivationPolicy.Whitelist => L10n.T("白名单"),
        ActivationPolicy.Blacklist => L10n.T("黑名单"),
        ActivationPolicy.AlwaysOff => L10n.T("总是关闭"),
        _ => L10n.T("未知模式")
    };

    /// <summary>
    /// Applies the profile an osu! player wants, in one click: only inside the game, whole touchpad mapped,
    /// no rotation or inversion, the touchpad's own relative movement filtered, and the virtual tablet
    /// backend when its driver is installed. Everything it touches is reported in the status line.
    /// </summary>
    private void QuickSetup_Click(object sender, RoutedEventArgs e)
    {
        var changes = new List<string>();

        if (!ActivationPolicy.Normalize(_settings.ActivationMode).Equals(RecommendedSettings.ActivationMode))
        {
            _settings.ActivationMode = RecommendedSettings.ActivationMode;
            changes.Add(L10n.T("只在白名单程序里生效"));
        }

        foreach (var entry in RecommendedSettings.Whitelist)
        {
            if (!_settings.WhitelistApplications.Any(existing =>
                    string.Equals(existing, entry, StringComparison.OrdinalIgnoreCase)))
            {
                _settings.WhitelistApplications.Add(entry);
                changes.Add(L10n.F($"白名单加入 {entry}"));
            }
        }

        _routing = null;
        // A missing tablet driver does not imply that VMulti is installed.
        const string backend = "tablet";
        if (!_settings.AutomaticGameOutput)
            changes.Add(L10n.T("按游戏自动选择输出"));
        _tabletRetryAtMs = 0;
        _tabletRetryAttempts = 0;
        _settings.AutomaticGameOutput = true;
        _settings.AutomaticTouchpad = true;
        _settings.GamePresetRevision = 1;
        if (_settings.OutputMonitorMode != "game")
        {
            _settings.OutputMonitorMode = "game";
            _settings.OutputMonitorIdentity = string.Empty;
            _settings.OutputMonitorKey = string.Empty;
            FollowGameDisplay(_serviceActive);
            RefreshMonitorChoices();
            changes.Add(L10n.T("虚拟笔跟随游戏所在屏幕"));
        }
        _gameUsesPen = _serviceActive && GameNeedsPen();
        _effectiveBackendOverride = null;

        if (!string.Equals(_settings.OutputBackend, backend, StringComparison.OrdinalIgnoreCase))
        {
            _settings.OutputBackend = backend;
            changes.Add(L10n.T("默认输出恢复为虚拟数位板"));
        }

        if (_settings.AreaLeft != RecommendedSettings.AreaLeft
            || _settings.AreaTop != RecommendedSettings.AreaTop
            || _settings.AreaWidth < RecommendedSettings.AreaWidth
            || _settings.AreaHeight < RecommendedSettings.AreaHeight)
        {
            _settings.AreaLeft = RecommendedSettings.AreaLeft;
            _settings.AreaTop = RecommendedSettings.AreaTop;
            _settings.AreaWidth = RecommendedSettings.AreaWidth;
            _settings.AreaHeight = RecommendedSettings.AreaHeight;
            changes.Add(L10n.T("映射区域恢复为整块触摸板"));
        }

        if (_settings.RotationDegrees != RecommendedSettings.RotationDegrees
            || _settings.InvertX != RecommendedSettings.InvertX
            || _settings.InvertY != RecommendedSettings.InvertY)
        {
            _settings.RotationDegrees = RecommendedSettings.RotationDegrees;
            _settings.InvertX = RecommendedSettings.InvertX;
            _settings.InvertY = RecommendedSettings.InvertY;
            changes.Add(L10n.T("清除旋转与反转"));
        }

        if (_settings.SuppressNativeMouseMove != RecommendedSettings.SuppressNativeMouseMove)
        {
            _settings.SuppressNativeMouseMove = RecommendedSettings.SuppressNativeMouseMove;
            changes.Add(L10n.T("过滤触摸板自身的相对移动"));
        }

        // Re-enter the running session so the new backend/area take effect immediately.
        SyncQuickSetupControls();
        SyncActivationModeOptions();
        SaveSettings();

        if (_serviceActive)
        {
            StopCapture();
            StartBackgroundCapture();
        }

        FooterStatus.Text = changes.Count == 0
            ? L10n.T("已经就是推荐配置，无需改动。")
            : L10n.T("已按 osu! 玩法配置好：") + string.Join(L10n.T("；"), changes) + L10n.T("。");

        AppLog.Write("quick setup: " + (changes.Count == 0 ? "already configured" : string.Join("; ", changes)));
        UpdateChecklist(force: true);
        UpdateAreaPreview();
    
        // The recommendation can change the backend; the "one step left" box and the first-run note have to
        // follow it, or they keep telling the player to install something that is no longer needed.
        UpdateDriverPrompt();
        UpdateFirstRunNote();
}

    /// <summary>Pushes the quick-setup result into the controls that show it.</summary>
    private void SyncQuickSetupControls()
    {
        _loading = true;
        try
        {
            ModeWhitelist.IsChecked = true;
            AutoTouchpadCheck.IsChecked = _settings.AutomaticTouchpad;
            BackendCombo.SelectedValue = _settings.AutomaticGameOutput ? "auto" : string.Equals(_settings.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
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

        UpdateApplicationLists();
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
        if (_previewPostPending || ReadPreview() is null)
            return;

        _previewPostPending = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _previewPostPending = false;
            if (_receiver is null || ReadPreview() is not { } latest || !IsVisible || IsMinimized)
                return;

            UpdateAreaPreviewDot(latest.Points, latest.ContactCount);
            if (DeviceTestTab.IsSelected)
                UpdateTouchPreview(latest.Points, latest.ContactCount);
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
            _lastGameDisplay = null;
            PointerInterop.InvalidateVirtualScreenCache();
            _monitorLists = null;
            _gameDisplay = null;
            RefreshMonitorChoices();
            FollowGameDisplay(_serviceActive);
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
        UpdateIndicator();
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
            AppLog.Write("session suspend failed: " + LogSafeException.Describe(ex));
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
        // StopCapture is what queues the USB/IP detach, so it has to run before the wait - waiting first watched a
        // queue that was still empty and the virtual device stayed mounted as a ghost after exit.
        if (_allowExit)
        {
            try { StopCapture(); }
            catch (Exception ex) { AppLog.Write("exit: stopping capture failed: " + LogSafeException.Describe(ex)); }
        }

        // 8 s: the backend itself allows 8 s for one detach, so waiting 3 s reported success while the
        // device was still attached and the next start had to recover from it.
        if (_allowExit && !VirtualTabletBackend.WaitForShutdown(TimeSpan.FromSeconds(8)))
            AppLog.Write("exit: the queued USB/IP detach did not finish in time");

        if (!_allowExit)
        {
            e.Cancel = true;
            Hide();
            FooterStatus.Text = L10n.T("程序仍在系统托盘运行。可从托盘菜单切换模式或完全退出。");
            return;
        }

        SystemEvents.SessionSwitch -= MainWindow_SessionSwitch;
        SystemEvents.PowerModeChanged -= MainWindow_PowerModeChanged;
        SystemEvents.DisplaySettingsChanged -= MainWindow_DisplaySettingsChanged;

        _statsTimer.Stop();
        _activationTimer.Stop();
        DisposePauseShortcut();
        _indicator?.Close();
        _indicator = null;
        _foregroundMonitor?.Dispose();
        _foregroundMonitor = null;

        // StopCapture already ran above; calling it twice gave an unguarded second chance to throw while the tray
        // icon and the device descriptors were still alive.
        try
        {
            // RefreshDevices keeps un-cleanly stopped readers alive on purpose; the exit path must agree, or a
            // reader thread keeps reading a descriptor that was just freed.
            if (_lastStopWasClean)
            {
                foreach (var device in _devices)
                    device.Dispose();
            }
            else
            {
                AppLog.Write("exit: previous reader did not stop cleanly; leaving device objects to the process exit");
            }

            _devices.Clear();
        }
        finally
        {
            if (_tray is not null)
            {
                _tray.Visible = false;
                _tray.Dispose();
                _tray = null;
            }
        }
    }
}
