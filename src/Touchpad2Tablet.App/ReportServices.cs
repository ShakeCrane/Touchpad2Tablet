using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows;
using AsusTouchpad;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Settings;
using Touchpad2Tablet.VirtualTablet;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.App;

/// <summary>
/// Everything the diagnostic report is made of, kept out of the window so the data shapes and the serialiser can
/// be read (and reasoned about) without scrolling through UI code.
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

/// <summary>Snapshot of the raw-input registration attempt, taken by the caller.</summary>
internal readonly record struct RegistrationSnapshot(bool Attempted, bool Succeeded, int Win32Error)
{
    public static RegistrationSnapshot FromReceiver() =>
        new(TouchpadReceiver.LastRegistration.Attempted,
            TouchpadReceiver.LastRegistration.Succeeded,
            TouchpadReceiver.LastRegistration.Win32Error);
}

/// <summary>Snapshot of the HID enumeration that produced the device list.</summary>
internal sealed record DiscoverySnapshot(
    long RawDevices,
    long NonHidDevices,
    long HidDevices,
    long Accepted,
    DateTimeOffset? DiscoveredAtUtc,
    long RejectedNotListed,
    IReadOnlyList<string> Rejected)
{
    public static DiscoverySnapshot Capture() => new(
        TouchpadDiscovery.RawDevices,
        TouchpadDiscovery.NonHidDevices,
        TouchpadDiscovery.HidDevices,
        TouchpadDiscovery.Accepted,
        TouchpadDiscovery.DiscoveredAtUtc,
        TouchpadDiscovery.RejectedNotListed,
        TouchpadDiscovery.Rejected.Select(r => r.Reason).ToArray());
}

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

    /// <summary>Session frames that carried no contact at all; "never in contact" is a claim about these.</summary>
    long FramesWithNoContacts,

    /// <summary>How long the session has run, which is the evidence behind any "nothing arrives" claim.</summary>
    double CaptureSeconds,

    /// <summary>Whether the active backend has a live output; false while capturing means no pen can move.</summary>
    bool OutputConnected,

    /// <summary>The program in the foreground when the report was taken; null when it was this app.</summary>
    string? ForegroundApplication,

    /// <summary>How many displays the output has to span; the page warns above one.</summary>
    int MonitorCount,

    /// <summary>The touchpad reported its own removal and is being re-acquired.</summary>
    bool DeviceRemoved,

    /// <summary>False when another program owns the emergency hotkey.</summary>
    bool HotkeyAvailable,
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
    double PrivateMb)
{
    /// <summary>Longest gap between two pen writes this session, in milliseconds.</summary>
    public int LongestPenGapMs { get; init; }

    /// <summary>Pen writes slower than the threshold this session.</summary>
    public long SlowPenWrites { get; init; }
}

internal static class DiagnosticReportService
{

    /// <summary>
    /// Where diagnostic reports are written. The "open report folder" button and the writer both come here: two
    /// literals would drift and the button would open an empty folder.
    /// </summary>
    public static string ReportDirectory => Path.Combine(SettingsStore.DirectoryPath, "Reports");

    /// <summary>Needed to explain "install the driver" failures: elevation cannot be granted later.</summary>
    private static bool IsElevated()
    {
        try
        {
            using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            return new System.Security.Principal.WindowsPrincipal(identity)
                .IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
        }
        catch
        {
            // Reading the token is not worth failing a report over.
            return false;
        }
    }

    public static (string Json, string FilePath) Generate(
        AppSettings settings,
        IReadOnlyCollection<TouchpadDevice> devices,
        DiagnosticRuntime? runtime = null,
        byte[]? firstRawReport = null,
        ContactReport? contactReport = null,
        IReadOnlyList<DiagnosticFinding>? verdict = null,
        DiagnosticDiagnoseSample? diagnose = null,
        RegistrationSnapshot? registration = null,
        DiscoverySnapshot? discovery = null)
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "0.1.0";
        var report = new
        {
            schemaVersion = 16,
            generatedAtUtc = DateTimeOffset.UtcNow,
            application = new { name = "Touchpad2Tablet", version },
            system = new
            {
                os = RuntimeInformation.OSDescription,

                // Two things that decide whether a driver issue is actionable from this session at all.
                sessionId = Process.GetCurrentProcess().SessionId,
                elevated = IsElevated(),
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
                usbipClientFound = VirtualTabletBackend.ClientPath is not null,
                // The page says "白名单未命中：<exe>" and "白名单是空的"; without these the report cannot.
                whitelist = (settings.WhitelistApplications ?? new List<string>()).ToArray(),
                whitelistCount = (settings.WhitelistApplications ?? new List<string>()).Count,
                monitorCount = runtime?.MonitorCount ?? 0
            },
            // One word first: per-item verdicts alone make "nothing is wrong" look like "many notes".
            status = DiagnosticAnalyzer.OverallStatus(verdict ?? Array.Empty<DiagnosticFinding>()),

            // And one sentence after it, for whoever receives this file: what was the program actually doing.
            summary = ReportSummary.Build(
                runtime.Capturing,

                // The effective backend, not the configured one: a maintainer reading "虚拟数位板" while the
                // window says "VMulti 虚拟笔" is looking at two different truths.
                runtime.EffectiveBackend,
                runtime.ForegroundApplication,
                runtime.Frames,
                DiagnosticAnalyzer.OverallStatus(verdict ?? Array.Empty<DiagnosticFinding>())),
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
                message = finding.Message,

                // Which button the app offered for this conclusion. "点下面的按钮" in the message is only
                // meaningful when the reader can see what that button was.
                action = finding.Action
            }).ToArray(),
            inputRegistration = new
            {
                attempted = (registration ?? RegistrationSnapshot.FromReceiver()).Attempted,
                succeeded = (registration ?? RegistrationSnapshot.FromReceiver()).Succeeded,
                win32Error = (registration ?? RegistrationSnapshot.FromReceiver()).Win32Error
            },
            discovery = discovery is null
                ? null
                : new
                {
                    rawDevices = discovery.RawDevices,
                    nonHidDevices = discovery.NonHidDevices,
                    hidDevices = discovery.HidDevices,
                    accepted = discovery.Accepted,
                    discoveredAtUtc = discovery.DiscoveredAtUtc,
                    rejectedCount = discovery.Rejected.Count + discovery.RejectedNotListed,
                    rejectedNotListed = discovery.RejectedNotListed,
                    rejected = discovery.Rejected.ToArray()
                },
            runtime = runtime is null ? null : new
            {
                capturing = runtime.Capturing,
                outputBackend = runtime.OutputBackend,
                virtualTablet = runtime.VirtualTabletState,
                outputConnected = runtime.OutputConnected,
                foregroundApplication = runtime.ForegroundApplication,
                deviceRemoved = runtime.DeviceRemoved,
                hotkeyAvailable = runtime.HotkeyAvailable,
                longestPenGapMs = runtime.LongestPenGapMs,
                slowPenWrites = runtime.SlowPenWrites,
                selectedDevice = runtime.SelectedDeviceName,
                deviceCount = runtime.DeviceCount,
                mouseFilter = runtime.GateState,
                frames = runtime.Frames,
                framesWithNoContacts = runtime.FramesWithNoContacts,
                captureSeconds = Math.Round(runtime.CaptureSeconds, 1),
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
            // Names only help the person who wrote them. The explanations travel with the file.
            notes = ReportFieldNotes.Notes,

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
        var reportDirectory = ReportDirectory;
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
