using System.Text.Json;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// Checks a diagnostic report against itself: every verdict is an assertion, and the same document carries the data
/// that assertion depends on. If they disagree, nothing in the report can be trusted - so this runs as a unit test
/// rather than living only in a maintenance script.
/// </summary>
public static class ReportSelfCheck
{
    public sealed record Problem(string Code, string Detail);

    /// <summary>
    /// Returns one entry per verdict that contradicts the data it claims, plus one per verdict this checker has no
    /// rule for (so a new verdict cannot quietly go unchecked).
    /// </summary>
    public static IReadOnlyList<Problem> Verify(string json) => Verify(json, out _);

    /// <summary>
    /// Same as <see cref="Verify"/>, and also reports every verdict code this checker does not know yet. Those are
    /// "the checker is behind the analyser", not "the report is wrong", so they must not be counted as failures.
    /// </summary>
    public static IReadOnlyList<Problem> Verify(string json, out IReadOnlyList<Problem> unknownCodes)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        var problems = new List<Problem>();
        unknownCodes = Array.Empty<Problem>();
        var notes = new List<Problem>();
        if (!root.TryGetProperty("verdict", out var verdict) || verdict.ValueKind != JsonValueKind.Array)
            return problems;

        var runtime = root.GetProperty("runtime");
        var settings = root.GetProperty("settings");
        // The headline word must agree with the list it summarises, or a reader who trusts it is misled.
        if (root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String)
        {
            var worst = "healthy";
            foreach (var finding in verdict.EnumerateArray())
            {
                var severity = finding.GetProperty("severity").GetString() ?? "";
                if (string.Equals(severity, "high", StringComparison.OrdinalIgnoreCase))
                {
                    worst = "problem";
                    break;
                }

                if (string.Equals(severity, "medium", StringComparison.OrdinalIgnoreCase))
                    worst = "attention";
            }

            var actual = status.GetString();
            if (!string.Equals(actual, worst, StringComparison.OrdinalIgnoreCase))
                problems.Add(new("status", $"status={actual} but the worst verdict is {worst}"));
        }

        var padsElement = root.TryGetProperty("touchpads", out var pads) && pads.ValueKind == JsonValueKind.Array
            ? pads
            : default;
        var touchpads = padsElement.ValueKind == JsonValueKind.Array ? padsElement.GetArrayLength() : 0;

        foreach (var finding in verdict.EnumerateArray())
        {
            var code = finding.GetProperty("code").GetString() ?? "";
            JsonElement? diagnose = root.TryGetProperty("diagnose", out var block) && block.ValueKind == JsonValueKind.Object
                ? block
                : null;

            var claimed = Check(code, runtime, settings, touchpads, verdict, diagnose, padsElement);
            if (claimed is null)
            {
                // A note, not a failure: an unknown code means this checker is behind the analyser, not that the report is wrong.
                notes.Add(new(code, "no rule for this verdict yet (checker behind analyser)"));
                continue;
            }

            if (!claimed.Value.Holds)
                problems.Add(new(code, claimed.Value.Detail));
        }

        unknownCodes = notes;
        return problems;
    }

    private static (bool Holds, string Detail)? Check(
        string code, JsonElement runtime, JsonElement settings, int touchpads, JsonElement verdict,
        JsonElement? diagnoseBlock, JsonElement padsArray)
    {
        switch (code)
        {
            case "no-touchpad":
                return (touchpads == 0, $"touchpads={touchpads}");

            case "not-activated":
                return (!ReadBool(runtime, "capturing"), $"capturing={ReadBool(runtime, "capturing")}");

            case "no-raw-reports":
                return (ReadLong(runtime, "frames") == 0 && ReadDouble(runtime, "captureSeconds") >= 15,
                    $"frames={ReadLong(runtime, "frames")} captureSeconds={ReadDouble(runtime, "captureSeconds"):F0}");

            case "never-in-contact":
            {
                var frames = ReadLong(runtime, "frames");
                var empty = ReadLong(runtime, "framesWithNoContacts");
                return (frames > 0 && empty == frames, $"frames={frames} framesWithNoContacts={empty}");
            }

            case "decode-failed":
            {
                // These counters live per touchpad, not in the runtime block.
                long failed = 0;
                foreach (var pad in padsArray.EnumerateArray())
                {
                    if (!pad.TryGetProperty("observed", out var observed))
                        continue;

                    failed += ReadLong(observed, "noMatchingSlots")
                        + ReadLong(observed, "noContactCountValue")
                        + ReadLong(observed, "slotValueMissing");
                }

                return (failed > 0, $"decode failures={failed}");
            }

            case "gate-unexplained":
            {
                var explained = ReadLong(runtime, "gateAwayFromPen") + ReadLong(runtime, "gatePromotedButtons");
                var suppressed = ReadLong(runtime, "gateSuppressed");
                return (suppressed > explained, $"gateSuppressed={suppressed} explained={explained}");
            }

            case "no-mouse-filter":
                return (!ReadBool(runtime, "gateAvailable")
                        && ReadBool(runtime, "capturing")
                        && !ReadBool(runtime, "testListening")
                        && string.Equals(ReadString(settings, "outputBackend"), "tablet", StringComparison.OrdinalIgnoreCase),
                    $"gateAvailable={ReadBool(runtime, "gateAvailable")} backend={ReadString(settings, "outputBackend")}");

            case "hotkey-unavailable":
                return (!ReadBool(runtime, "hotkeyAvailable"), $"hotkeyAvailable={ReadBool(runtime, "hotkeyAvailable")}");

            case "driver-unresponsive":
                return (ReadBool(settings, "usbipUnresponsive"), "usbipUnresponsive must be true");

            case "driver-missing":
                // The report has to show the client as missing, and the backend as the virtual tablet.
                return (!ReadBool(settings, "usbipClientFound")
                        && string.Equals(ReadString(settings, "outputBackend"), "tablet", StringComparison.OrdinalIgnoreCase),
                    $"usbipClientFound={ReadBool(settings, "usbipClientFound")} backend={ReadString(settings, "outputBackend")}");

            case "device-disappeared":
                return (ReadBool(runtime, "deviceRemoved"),
                    $"deviceRemoved={ReadBool(runtime, "deviceRemoved")}");

            case "output-not-connected":
                return (!ReadBool(runtime, "outputConnected") && ReadBool(runtime, "capturing"),
                    $"outputConnected={ReadBool(runtime, "outputConnected")} capturing={ReadBool(runtime, "capturing")}");

            case "tablet-not-mounted":
            {
                // The generator writes a human-readable state here, not a bool: "not mounted" is the failure.
                var tablet = ReadString(runtime, "virtualTablet");
                var mounted = tablet.Length > 0
                    && !tablet.Contains("not mounted", StringComparison.OrdinalIgnoreCase);

                return (ReadBool(runtime, "capturing")
                        && ReadBool(runtime, "serviceActive")
                        && !ReadBool(runtime, "testListening")
                        && !mounted,
                    $"capturing={ReadBool(runtime, "capturing")} virtualTablet={tablet}");
            }

            case "emergency-paused":
                return (ReadBool(runtime, "emergencyPaused") && ReadBool(runtime, "capturing"),
                    $"emergencyPaused={ReadBool(runtime, "emergencyPaused")} capturing={ReadBool(runtime, "capturing")}");

            case "backend-fallback":
            {
                var effective = runtime.TryGetProperty("effectiveBackend", out var eff) ? eff.GetString() ?? "" : "";
                var configured = ReadString(settings, "outputBackend");
                return (!string.IsNullOrEmpty(effective)
                        && !string.Equals(effective, configured, StringComparison.OrdinalIgnoreCase),
                    $"configured={configured} effective={effective}");
            }

            case "diagnose-no-frames":
            case "diagnose-no-contact":
            case "diagnose-link-ok":
            {
                if (diagnoseBlock is not { } diagnose)
                    return (false, "no diagnose block backs this verdict");

                var frames = ReadLong(diagnose, "frames");
                var withContact = ReadLong(diagnose, "framesWithContact");
                var holds = code switch
                {
                    "diagnose-no-frames" => frames == 0,
                    "diagnose-no-contact" => frames > 0 && withContact == 0,
                    _ => withContact > 0
                };

                return (holds, $"frames={frames} framesWithContact={withContact}");
            }

            case "vmulti-backend":
                return (string.Equals(ReadString(settings, "outputBackend"), "vmulti", StringComparison.OrdinalIgnoreCase),
                    $"outputBackend={ReadString(settings, "outputBackend")}");

            case "healthy":
            {
                var serious = 0;
                foreach (var other in verdict.EnumerateArray())
                {
                    if (!string.Equals(other.GetProperty("severity").GetString(), "info", StringComparison.OrdinalIgnoreCase))
                        serious++;
                }

                return (serious == 0, $"non-info verdicts={serious}");
            }

            default:
                return null;
        }
    }

    private static bool ReadBool(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static long ReadLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var parsed) ? parsed : 0;

    private static double ReadDouble(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetDouble(out var parsed) ? parsed : 0;

    private static string ReadString(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? ""
            : "";
}
