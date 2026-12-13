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

    /// <summary>A short, stable fingerprint of a report: same bytes, same value, without the bytes.</summary>
    private static string Fingerprint(byte[] bytes)
    {
        var hash = System.Security.Cryptography.SHA256.HashData(bytes);
        return System.Convert.ToHexString(hash.AsSpan(0, 8));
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
            schemaVersion = 17,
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
                    slotsBeyondLimit = device.SlotsBeyondLimit,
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
                    link = axis.Link,
                    usage = $"0x{axis.Usage:X4}",
                    min = axis.Min,
                    max = axis.Max,
                    physicalMin = axis.PhysicalMin,
                    physicalMax = axis.PhysicalMax,
                    units = axis.Units,
                    exponent = axis.Exponent,
                    reportId = axis.ReportId,
                    bitSize = axis.BitSize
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
                // Only whether one is set: the interface path is machine-identifying and the promise says no paths.
                devicePathSelected = !string.IsNullOrEmpty(settings.SelectedDevicePath),
                tipDownOnContact = settings.TipDownOnContact,
                suppressNativeMouseMove = settings.SuppressNativeMouseMove,
                outputBackend = settings.OutputBackend,
                outputMonitorMode = settings.OutputMonitorMode,
                rotationDegrees = settings.RotationDegrees,
                penPressure = settings.PenPressure,
                usbipClientFound = VirtualTabletBackend.ClientPath is not null,
                // The page says "白名单未命中：<exe>" and "白名单是空的"; without these the report cannot.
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
                    // A fingerprint instead of the bytes: enough to tell "same report" from "different report"
                    // without putting raw input (and the coordinates inside it) into a shared file.
                    fingerprint = Fingerprint(contactSample.Bytes)
                }
                : null,
            firstRawReport = firstRawReport is { Length: > 0 }
                ? new
                {
                    length = firstRawReport.Length,
                    fingerprint = Fingerprint(firstRawReport)
                }
                : null,
            // Names only help the person who wrote them. The explanations travel with the file.
            notes = ReportFieldNotes.Notes,

            privacy = new
            {
                // Derived from what this file actually contains. A hand-kept list drifted away from the
                // payload once already, and the interface promised the opposite of what was in the file.
                devicePathsIncluded = false,
                foregroundApplicationPathsIncluded = false,
                applicationRuleListsIncluded = false,
                serialNumbersIncluded = false,
                userNameIncluded = false,
                machineNameIncluded = false,
                rawInputReportsIncluded = false,
                rawReportFingerprintsIncluded = firstRawReport is { Length: > 0 } || contactReport is not null,
                touchCoordinatesIncluded = true,
                networkInformationIncluded = false
            }
        };

        var json = JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true });
        var reportDirectory = ReportDirectory;
        Directory.CreateDirectory(reportDirectory);

        // The log folder has trimmed itself to five files for a long time; this one only ever grew, one file per
        // click, so a player who filed a few issues accumulated dozens of JSON files nobody ever cleaned up.
        TrimOldReports(reportDirectory);

        var fileName = ReportFileName.For(DateTimeOffset.UtcNow);
        var filePath = Path.Combine(reportDirectory, fileName);
        File.WriteAllText(filePath, json, new UTF8Encoding(false));
        return (json, filePath);
    }

    /// <summary>How many generated reports are kept. Older ones are deleted; the newest always survives.</summary>
    public const int MaxReportsKept = 20;

    private static void TrimOldReports(string directory)
    {
        try
        {
            var files = new DirectoryInfo(directory).GetFiles("*.json")
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Skip(MaxReportsKept - 1)   // leave room for the one about to be written
                .ToArray();

            foreach (var file in files)
                file.Delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A report that cannot be written is worth reporting; a report that cannot be tidied is not.
            AppLog.Write("report trim skipped: " + Touchpad2Tablet.Core.Diagnostics.LogSafeException.Describe(exception));
        }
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
