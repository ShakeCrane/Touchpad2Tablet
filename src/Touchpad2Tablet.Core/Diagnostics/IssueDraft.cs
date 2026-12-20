using System;
using System.Linq;

namespace Touchpad2Tablet.Core.Diagnostics;

public static class IssueDraft
{
    public static bool CanUsePrevious(DiagnosticFacts current, DiagnosticFacts last, bool automatic,
        bool leavingGame = false)
    {
        if ((!leavingGame && (current.ServiceActive || current.Capturing)) || current.TestListening || current.EmergencyPaused
            || current.OutputFailure != Input.OutputFault.None && current.OutputFailure != last.OutputFailure
            || current.DeviceRemoved || current.EnumerationRan && current.DevicesAccepted == 0
            || current.RegistrationAttempted && !current.RegistrationSucceeded
            || !string.IsNullOrEmpty(current.LastInputError) && current.LastInputError != last.LastInputError
            || !string.IsNullOrEmpty(current.ReceiverStartupError) && current.ReceiverStartupError != last.ReceiverStartupError
            || current.ActivationMode != last.ActivationMode
            || !automatic && current.OutputBackend != last.OutputBackend)
            return false;

        if (last.NeedsPen && (last.OutputBackend == "vmulti" && current.WaitingForGames is { Pen: false }
            || current.PenDriver != last.PenDriver))
            return false;
        if (last.NeedsTablet && (current.WaitingForGames is { Tablet: false }
            || current.UsbIpClientFound != last.UsbIpClientFound || current.UsbIpUnresponsive != last.UsbIpUnresponsive))
            return false;

        // A successful game must not hide a different missing driver on the start page.
        return !last.OutputConnected || last.PenWrites == 0 || last.OutputFailure != Input.OutputFault.None
            || !(current.PenUnavailable || current.NeedsTablet && (!current.UsbIpClientFound || current.UsbIpUnresponsive));
    }

    public static string Diagnosis(DiagnosticFacts facts, DiagnosticFinding? observation = null)
    {
        if (facts.EmergencyPaused) return "emergency-paused";
        if (facts.DeviceRemoved) return "removed";
        if (facts.EnumerationRan && facts.DevicesAccepted == 0) return "no-touchpad";
        if (facts.RegistrationAttempted && !facts.RegistrationSucceeded) return "registration";
        if (facts.OutputFailure == Input.OutputFault.PenWrite && !facts.OutputConnected) return "pen-write";
        if (facts.OutputFailure == Input.OutputFault.PenOpen && !facts.OutputConnected)
            return facts.PenUnavailable ? "pen-" + facts.PenDriver : "pen-open";
        if (!string.IsNullOrEmpty(facts.ReceiverStartupError)) return "receiver-start-failed";
        if (!string.IsNullOrEmpty(facts.LastInputError)) return "input-error";
        if (facts.PenUnavailable) return "pen-" + facts.PenDriver;
        if (facts.NeedsTablet && facts.UsbIpUnresponsive) return "driver-unresponsive";
        if (facts.NeedsTablet && !facts.UsbIpClientFound) return "tablet-driver";
        if (observation is { Severity: DiagnosticAnalyzer.High or DiagnosticAnalyzer.Medium })
            return observation.Code;
        var finding = DiagnosticAnalyzer.TopForHint(DiagnosticAnalyzer.Analyze(facts));
        return finding?.Code ?? (facts.PenWrites > 0 ? "output-written" : facts.Capturing ? "capture" : "idle");
    }

    // Never include free-form findings, device labels, process names or paths.
    public static string Build(Version version, int build, uint? vendor, uint? product, DiagnosticFacts facts,
        bool previous, bool repair, string? diagnosis)
    {
        var device = vendor is uint v && product is uint p ? $"{v:X4}:{p:X4}" : "none";
        var mode = facts.ActivationMode is "Whitelist" or "Blacklist" or "AlwaysOn" or "AlwaysOff"
            ? facts.ActivationMode : "unknown";
        static string Backend(string value) => value is "tablet" or "vmulti" ? value : "unknown";
        var output = Backend(facts.OutputBackend);
        var effective = Backend(string.IsNullOrEmpty(facts.EffectiveBackend) ? facts.OutputBackend : facts.EffectiveBackend);
        var code = diagnosis is { Length: > 0 and <= 48 } && diagnosis.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
            ? diagnosis : "unknown";
        var game = facts.Game is "osu-stable" or "osu-lazer" or "estella" or "inari" ? facts.Game : "other";
        var route = facts.Route is "auto" or "override" or "fixed" ? facts.Route : "unknown";
        var pen = facts.PenDriver is "ready" or "conflict" or "unavailable" or "missing" ? facts.PenDriver : "unchecked";
        var routing = facts.WaitingForGames switch
        {
            { Pen: true, Tablet: true } => "waiting=vmulti+tablet",
            { Pen: true } => "waiting=vmulti",
            { Tablet: true } => "waiting=tablet",
            { } => "waiting=none",
            null => $"{output}->{effective} | connected={facts.OutputConnected}"
        };
        var title = $"[Input] {game} / {code} ({device})";
        var body = L10n.T("游戏及版本（如 osu! stable / lazer、Estella）：\n操作与实际现象：\n预期结果：\n\n")
            + $"T2T {version} | Windows build {build} | PTP {device} ({facts.DevicesAccepted})\n"
            + $"{(previous ? "Last capture" : "Current")} | {mode} | {route} | paused={facts.EmergencyPaused} | {routing}\n";
        if (facts.OutputFailure != Input.OutputFault.None && Enum.IsDefined(facts.OutputFailure))
            body += $"lastOutputFault={facts.OutputFailure}\n";
        if (facts.NeedsTablet)
            body += $"USB/IP={(repair || facts.UsbIpUnresponsive ? "unresponsive" : facts.UsbIpClientFound ? "found" : "missing")}\n";
        if (facts.NeedsPen)
            body += $"VMulti={pen}\n";
        if (facts.DevicesAccepted > 1)
            body += $"source={(facts.AutomaticTouchpad ? "auto" : "fixed")}\n";
        if (facts.PenWrites == 0 && facts.DevicesAccepted > 0 && facts.DescriptorStatus is
            "ok" or "no-contact" or "lift-mismatch" or "axis-mismatch" or "unsupported" or "no-slot")
            body += $"descriptor={facts.DescriptorStatus}\n";
        if (facts.DeviceRemoved)
            body += "Device removed\n";
        if (facts.DevicesAccepted == 0)
        {
            var reason = facts.FirstRejectionReason switch
            {
                "no preparsed data" => "no-preparsed-data",
                "RIDI_DEVICEINFO failed" => "device-info",
                string r when r.StartsWith("no complete contact slots", StringComparison.Ordinal) => "incomplete-slots",
                string r when r.StartsWith("这不是 Precision Touchpad", StringComparison.Ordinal) => "non-ptp",
                _ => "unknown"
            };
            body += $"scan={facts.EnumerationRan} rejected={facts.DevicesRejected} reason={reason}\n";
        }
        if (facts.RegistrationAttempted && !facts.RegistrationSucceeded)
            body += $"RawInput error={facts.RegistrationWin32Error}\n";
        if (!facts.HotkeyAvailable)
            body += $"hotkeyError={facts.HotkeyError}\n";
        if (facts.Capturing)
        {
            body += $"seconds={(int)facts.CaptureSeconds} bytes={facts.ReportBytes} raw={facts.RawReports} frames={facts.FramesDecoded} empty={facts.FramesWithNoContacts} writes={facts.PenWrites}\n";
            if (effective == "vmulti" && facts.UnchangedPenFrames > 0)
                body += $"unchanged={facts.UnchangedPenFrames}\n";
            if (effective == "tablet" && facts.TabletQueueDrops > 0)
                body += $"queueDrops={facts.TabletQueueDrops}\n";
            if (facts.PenWrites > 0)
            {
                body += $"tip={facts.TipEnabled} monitors={facts.MonitorCount}";
                if (effective == "vmulti" && facts.DisplayRoute == "game")
                    body += $" follow={facts.FollowsGameDisplay}";
                body += $" gate={facts.GateAvailable}";
                if (facts.GateAvailable && facts.GateSuppressed >= 0)
                    body += $" suppressed={facts.GateSuppressed}";
                body += "\n";
            }
            if (effective == "vmulti" && facts.PenWrites > 0
                && (facts.MonitorCount > 1 || facts.DisplayRoute == "fallback")
                && facts.DisplayRoute is "game" or "all" or "index" or "primary" or "fallback")
                body += $"display={facts.DisplayRoute}\n";
            if (facts.HandleMismatchDrops + facts.NoMatchingSlots + facts.NoContactCountValue
                + facts.SlotValueMissing + facts.DeclaredCountMismatches > 0)
                body += $"handle={facts.HandleMismatchDrops} slots={facts.NoMatchingSlots} count={facts.NoContactCountValue} missing={facts.SlotValueMissing} mismatch={facts.DeclaredCountMismatches}\n";
        }
        return "https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?title="
            + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
    }
}
