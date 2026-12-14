using System;
using System.Linq;

namespace Touchpad2Tablet.Core.Diagnostics;

public static class IssueDraft
{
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
        var title = $"[Input] {code} ({device})";
        var body = "游戏及版本（如 osu! stable / lazer、Estella）：\n操作与实际现象：\n预期结果：\n\n"
            + $"T2T {version} | Windows build {build} | PTP {device} ({facts.DevicesAccepted})\n"
            + $"{(previous ? "Last capture" : "Current")} | {mode} | paused={facts.EmergencyPaused} | {output}->{effective} | connected={facts.OutputConnected}\n";
        if (output == "tablet")
            body += $"USB/IP={(repair ? "unresponsive" : facts.UsbIpClientFound ? "found" : "missing")}\n";
        if (facts.RegistrationAttempted && !facts.RegistrationSucceeded)
            body += $"RawInput error={facts.RegistrationWin32Error}\n";
        if (facts.Capturing)
            body += $"raw={facts.RawReports} frames={facts.FramesDecoded} empty={facts.FramesWithNoContacts} writes={facts.PenWrites}\n";
        return "https://github.com/ShakeCrane/Touchpad2Tablet/issues/new?title="
            + Uri.EscapeDataString(title) + "&body=" + Uri.EscapeDataString(body);
    }
}
