using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;
using AsusTouchpad;
using Touchpad2Tablet.Core.Settings;
using System.Diagnostics;
using System.Text;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

// The stored profile and the few OS integrations that belong with it. Kept beside the window, not inside it,
// so the data shape can be read without scrolling through UI code.
internal sealed class AppSettings
{
    /// <summary>Bumped whenever a stored value has to be reinterpreted; see <see cref="SettingsStore.Load"/>.</summary>
    public const int CurrentSchema = SettingsMigration.CurrentSchema;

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
    public bool AutomaticTouchpad { get; set; }
    public string SelectedDevicePath { get; set; } = "";
    public string SelectedDeviceSignature { get; set; } = "";
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public string ActivationMode { get; set; } = RecommendedSettings.ActivationMode;
    public List<string> WhitelistApplications { get; set; } = new(RecommendedSettings.Whitelist);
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
    public bool SuppressNativeMouseMove { get; set; } = RecommendedSettings.SuppressNativeMouseMove;
    /// <summary>Rotates the mapped area about its centre, in degrees.</summary>
    public double RotationDegrees { get; set; }
    /// <summary>"vmulti" (default) or "tablet" for the virtual HID tablet backend.</summary>
    /// <summary>
    /// Default output backend. The virtual tablet is the product's point: it is the only backend that makes
    /// lazer's Tablet settings (area, rotation, pressure threshold) actually work. When the driver is not
    /// installed yet the app says so and offers to install it instead of silently doing nothing.
    /// </summary>
    public Dictionary<string, string> GameOutputs { get; set; } = new();
    public bool ShowGameIndicator { get; set; } = true;
    public double IndicatorX { get; set; } = 0.985;
    public double IndicatorY { get; set; } = 0.025;
    public int GamePresetRevision { get; set; }
    public bool AutomaticGameOutput { get; set; }
    public string OutputBackend { get; set; } = "tablet";

    /// <summary>Where the pen is mapped: "all" (the whole desktop), "primary" or "index".</summary>
    public string OutputMonitorMode { get; set; } = "all";

    /// <summary>Zero-based display index used when <see cref="OutputMonitorMode"/> is "index".</summary>
    public int OutputMonitorIndex { get; set; }

    /// <summary>
    /// The physical rectangle of the chosen display, e.g. "1920,0,2560x1440". The index above is renumbered whenever a
    /// monitor is unplugged or the primary changes, which used to point a saved profile at a different screen silently.
    /// </summary>
    public string OutputMonitorIdentity { get; set; } = string.Empty;
    public string OutputMonitorKey { get; set; } = string.Empty;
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

    /// <summary>True when the corrupt profile was replaced by its backup instead of the defaults.</summary>
    public static bool RecoveredFromBackup { get; private set; }

    /// <summary>Where the unreadable profile was moved, so a maintainer can see what went wrong.</summary>
    public static string? CorruptProfilePath { get; private set; }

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

        // A temporary file left behind by a kill during a save is never the profile: remove it so the folder does not
        // accumulate debris and so nobody has to wonder which of the two files is real.
        TryDeleteTemporaryFile();

        try
        {
            settings = storedProfileExisted
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex)
        {
            // A corrupt profile must not look like a fresh install (that would also change first-run behaviour):
            // set it aside, then try the backup, which until now was written and never read.
            AppLog.Write("settings could not be read: " + LogSafeException.Describe(ex));
            ProfileCorrupt = true;
            QuarantineCorruptProfile();

            if (TryLoadBackup(out var recovered))
            {
                AppLog.Write("settings: recovered from settings.json.bak");

                // The backup goes through the same checks and the same migration as any other profile. Returning it
                // straight from here skipped every clamp, the area repair and the schema step, so a recovery could run
                // on values nothing had checked.
                RecoveredFromBackup = true;
                settings = recovered;
            }
            else
            {
                AppLog.Write("settings: no usable backup; starting from defaults");
                settings = new AppSettings();
                storedProfileExisted = false;
            }
        }

        if (!storedProfileExisted)
        {
            // A fresh profile already has the current defaults; recording a migration for it would
            // only add noise to the log and write the file before the user changed anything.
            settings.SchemaVersion = AppSettings.CurrentSchema;
            settings.WasCreated = true;

            // Out of the box the virtual tablet is the intended backend. If its driver is missing the app
            // keeps the choice (so the UI can offer to install it) but says so loudly in the log.
            settings.AutomaticTouchpad = true;
            settings.GamePresetRevision = 1;
            settings.OutputMonitorMode = "game";
            settings.AutomaticGameOutput = true;
            settings.OutputBackend = "tablet";
            AppLog.Write(VirtualTabletBackend.ClientPath is not null
                ? "first run: starting on the virtual tablet backend"
                : "first run: virtual tablet selected but the USB/IP driver is missing; "
                  + "the setup page offers to install it");

            if (!ForceSafeMode) return settings;
        }

        settings.GameOutputs ??= new();
        if (ForceSafeMode)
        {
            settings.AutomaticTouchpad = false;
            settings.AutomaticGameOutput = false;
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
        // half-written profile cannot ask for a rotation the preview never shows. Math.Clamp passes NaN straight
        // through (both comparisons are false), and NaN would then reach the pen as a coordinate and the sliders as
        // their value - so finiteness is checked first.
        settings.RotationDegrees = Safe(settings.RotationDegrees, -45, 45, 0);
        settings.PenPressure = (int)Safe(settings.PenPressure, 1, 8191, 2048);
        settings.AreaWidth = Safe(settings.AreaWidth, 1, 100, 100);
        settings.AreaHeight = Safe(settings.AreaHeight, 1, 100, 100);
        settings.AreaLeft = Safe(settings.AreaLeft, 0, 99, 0);
        settings.AreaTop = Safe(settings.AreaTop, 0, 99, 0);

        // A list with blanks, nulls or tens of thousands of entries is either hand-edited or a bug elsewhere. Blanks
        // can never match anything, and the scan runs four times a second on the UI thread.
        settings.WhitelistApplications = (settings.WhitelistApplications ?? new(RecommendedSettings.Whitelist))
            .Where(entry => !string.IsNullOrWhiteSpace(entry))
            .Take(MaxRuleEntries)
            .ToList();
        settings.BlacklistApplications = (settings.BlacklistApplications ?? new())
            .Where(entry => !string.IsNullOrWhiteSpace(entry))
            .Take(MaxRuleEntries)
            .ToList();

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

        if (settings.GamePresetRevision == 0 && !ForceSafeMode)
        {
            if (settings.AutomaticGameOutput && settings.ActivationMode == ActivationPolicy.Whitelist
                && RecommendedSettings.IsOriginalGameList(settings.WhitelistApplications))
                settings.WhitelistApplications.Add("Inari.exe");
            settings.GamePresetRevision = 1;
        }

        var migration = SettingsMigration.Apply(settings.SchemaVersion, settings.TipDownOnContact);
        if (migration.Changed)
        {
            var wasPressingTip = settings.TipDownOnContact;
            settings.TipDownOnContact = migration.TipDownOnContact;
            settings.SchemaVersion = migration.SchemaVersion;
            AppLog.Write($"settings migrated to schema {migration.SchemaVersion}: "
                + $"tipDown {wasPressingTip} -> {migration.TipDownOnContact} (move-only)");
            // If this write fails the migration simply runs again next launch. Worth a line in the log:
            // otherwise the profile silently stays on the old schema and nobody can tell why.
            try { Save(settings); }
            catch (Exception ex) { AppLog.Write("could not save migrated settings: " + LogSafeException.Describe(ex)); }
        }

        return settings;
    }


    private static void TryDeleteTemporaryFile()
    {
        try
        {
            var temp = FilePath + ".tmp";
            if (File.Exists(temp))
                File.Delete(temp);
        }
        catch
        {
            // best effort: a leftover file is harmless, only untidy
        }
    }

    /// <summary>Moves an unreadable profile aside instead of letting the next save overwrite the only good backup.</summary>
    private static void QuarantineCorruptProfile()
    {
        try
        {
            var spoiled = FilePath + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            File.Move(FilePath, spoiled, overwrite: true);
            CorruptProfilePath = spoiled;
            AppLog.Write("settings: kept the unreadable profile as " + Path.GetFileName(spoiled));
        }
        catch
        {
            // If it cannot be moved, leaving it is still better than deleting it.
        }
    }

    /// <summary>Reads the previous profile. The backup was written on every save and read by nothing.</summary>
    private static bool TryLoadBackup(out AppSettings settings)
    {
        settings = new AppSettings();
        try
        {
            var backup = Path.Combine(DirectoryPath, "settings.json.bak");
            if (!File.Exists(backup))
                return false;

            var restored = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(backup));
            if (restored is null)
                return false;

            settings = restored;
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write("settings: the backup could not be read either: " + LogSafeException.Describe(ex));
            return false;
        }
    }


    /// <summary>How many entries a rule list may hold; the match runs on the UI thread four times a second.</summary>
    private const int MaxRuleEntries = ActivationPolicy.MaxRuleEntries;

    /// <summary>Clamps a number from the profile, treating anything that is not a finite number as the default.</summary>
    private static double Safe(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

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

        // Write, then push the bytes to the disk before the rename. Without the flush a power cut can leave the rename
        // recorded and the contents not, i.e. an empty settings.json that looks like a corrupt profile.
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
        {
            writer.Write(JsonSerializer.Serialize(settings, Options));
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }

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

    /// <summary>
    /// True when the Run value exists but points at a different executable - the case after the program was
    /// installed to a new folder, where the old value either launches the wrong copy or nothing at all.
    /// </summary>
    public static bool PointsSomewhereElse()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        var value = key?.GetValue(ValueName) as string;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? "";
        return !string.IsNullOrWhiteSpace(exe) && !value.Contains(exe, StringComparison.OrdinalIgnoreCase);
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true)
            ?? throw new InvalidOperationException(L10n.T("无法打开当前用户的 Windows 启动项。"));

        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var exe = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(exe))
            throw new InvalidOperationException(L10n.T("无法确定程序路径。"));

        key.SetValue(ValueName, $"\"{exe}\" --minimized");
    }
}
