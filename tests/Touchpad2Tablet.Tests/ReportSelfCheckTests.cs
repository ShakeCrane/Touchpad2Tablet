using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The report is both an assertion and its own evidence, so it must be able to pass its own cross-check. These
/// tests pin the rules: a verdict that contradicts its data is a failure, and a verdict with no rule is called out
/// so a new verdict cannot quietly go unchecked.
/// </summary>
public class ReportSelfCheckTests
{
    private const string Template = """
        {
          "schemaVersion": 8,
          "status": "STATUS",
          "diagnose": DIAGNOSE,
          "verdict": [ VERDICTS ],
          "settings": { "outputBackend": "BACKEND" },
          "runtime": {
            "capturing": CAPTURING,
            "serviceActive": SERVICE,
            "testListening": TEST,
            "emergencyPaused": EMERGENCY,
            "virtualTabletRunning": TABLET,
            "gateAvailable": GATE,
            "effectiveBackend": "EFFECTIVE",
            "gateSuppressed": SUPPRESSED,
            "gateAwayFromPen": AWAY,
            "gatePromotedButtons": BUTTONS,
            "frames": FRAMES,
            "framesWithNoContacts": EMPTY,
            "captureSeconds": SECONDS,
            "virtualTablet": "TABLET_STATE"
          },
          "touchpads": [ { "observed": { "noMatchingSlots": NOSLOTS,
                                        "noContactCountValue": NOVALUE,
                                        "slotValueMissing": SLOTMISSING } } ]
        }
        """;

    private static string Build(
        string verdicts,
        string? status = null,
        string diagnoseBlock = "null",
        string backend = "vmulti",
        string effective = "vmulti",
        bool capturing = false,
        bool service = false,
        bool test = false,
        bool emergency = false,
        bool tablet = false,
        bool gate = false,
        long suppressed = -1,
        long away = -1,
        long buttons = -1,
        long raw = 0,
        long frames = 0,
        long empty = 0,
        long noSlots = 0,
        long noValue = 0,
        long slotMissing = 0,
        double seconds = 0,
        string pads = "")
    {
        status ??= verdicts.Contains("\"high\"", StringComparison.Ordinal) ? "problem"
            : verdicts.Contains("\"medium\"", StringComparison.Ordinal) ? "attention"
            : "healthy";

        return Template
            .Replace("VERDICTS", verdicts)
            .Replace("STATUS", status)
            .Replace("DIAGNOSE", diagnoseBlock)
            .Replace("BACKEND", backend)
            .Replace("EFFECTIVE", effective)
            .Replace("CAPTURING", capturing ? "true" : "false")
            .Replace("SERVICE", service ? "true" : "false")
            .Replace("TEST", test ? "true" : "false")
            .Replace("EMERGENCY", emergency ? "true" : "false")
            .Replace("TABLET", tablet ? "true" : "false")
            .Replace("GATE", gate ? "true" : "false")
            .Replace("SUPPRESSED", suppressed.ToString())
            .Replace("AWAY", away.ToString())
            .Replace("BUTTONS", buttons.ToString())
            .Replace("RAW", raw.ToString())
            .Replace("FRAMES", frames.ToString())
            .Replace("EMPTY", empty.ToString())
            .Replace("NOSLOTS", noSlots.ToString())
            .Replace("NOVALUE", noValue.ToString())
            .Replace("SLOTMISSING", slotMissing.ToString())
            .Replace("SECONDS", seconds.ToString("F1"))
            .Replace("TABLET_STATE", tablet ? "mounted" : "not mounted");
    }

    private static string Verdict(string severity, string code) =>
        $$"""{ "severity": "{{severity}}", "code": "{{code}}", "message": "m" }""";

    [Fact]
    public void ATruthfulReportPasses()
    {
        var json = Build(Verdict("medium", "not-activated"), capturing: false);
        Assert.Empty(ReportSelfCheck.Verify(json));
    }

    [Fact]
    public void AVerdictThatContradictsItsDataIsReported()
    {
        // "not-activated" while capturing is a lie about the same document.
        var json = Build(Verdict("medium", "not-activated"), capturing: true);
        var problem = Assert.Single(ReportSelfCheck.Verify(json));
        Assert.Equal("not-activated", problem.Code);
    }

    [Fact]
    public void NeverInContactNeedsEveryFrameToBeEmpty()
    {
        var ok = Build(Verdict("high", "never-in-contact"), capturing: true, raw: 500, frames: 500, empty: 500, seconds: 60);
        Assert.Empty(ReportSelfCheck.Verify(ok));

        var wrong = Build(Verdict("high", "never-in-contact"), capturing: true, raw: 500, frames: 500, empty: 10, seconds: 60);
        Assert.Single(ReportSelfCheck.Verify(wrong), p => p.Code == "never-in-contact");
    }

    [Fact]
    public void SilenceNeedsEnoughTimeBehindIt()
    {
        var tooEarly = Build(Verdict("high", "no-raw-reports"), capturing: true, test: true, raw: 0, seconds: 5);
        Assert.Single(ReportSelfCheck.Verify(tooEarly), p => p.Code == "no-raw-reports");

        var waited = Build(Verdict("high", "no-raw-reports"), capturing: true, test: true, raw: 0, seconds: 20);
        Assert.Empty(ReportSelfCheck.Verify(waited));
    }

    [Fact]
    public void UnexplainedSuppressionsAreReported()
    {
        var json = Build(Verdict("medium", "gate-unexplained"), gate: true, suppressed: 100, away: 90, buttons: 2);
        Assert.Empty(ReportSelfCheck.Verify(json));

        var consistent = Build("", gate: true, suppressed: 100, away: 98, buttons: 2);
        Assert.Empty(ReportSelfCheck.Verify(consistent));
    }

    [Fact]
    public void AHealthyVerdictCannotCoexistWithSeriousOnes()
    {
        var both = Build(Verdict("info", "healthy") + "," + Verdict("high", "no-touchpad"), pads: "");
        Assert.Single(ReportSelfCheck.Verify(both), p => p.Code == "healthy");
    }

    [Fact]
    public void ABackendFallbackVerdictNeedsTheTwoBackendsToDiffer()
    {
        var truthful = Build(Verdict("info", "backend-fallback"), backend: "tablet", effective: "vmulti");
        Assert.Empty(ReportSelfCheck.Verify(truthful));

        var wrong = Build(Verdict("info", "backend-fallback"), backend: "tablet", effective: "tablet");
        Assert.Single(ReportSelfCheck.Verify(wrong), p => p.Code == "backend-fallback");
    }

    [Fact]
    public void AStatusThatDisagreesWithItsOwnListIsReported()
    {
        var truthful = Build(Verdict("medium", "not-activated"), status: "attention", capturing: false);
        Assert.Empty(ReportSelfCheck.Verify(truthful));

        var wrong = Build(Verdict("medium", "not-activated"), status: "healthy", capturing: false);
        Assert.Single(ReportSelfCheck.Verify(wrong), p => p.Code == "status");

        var worse = Build(Verdict("high", "no-touchpad"), status: "attention", pads: "");
        Assert.Single(ReportSelfCheck.Verify(worse), p => p.Code == "status");
    }

    [Theory]
    [InlineData("diagnose-no-frames", 0, 0, true)]
    [InlineData("diagnose-no-frames", 5, 0, false)]
    [InlineData("diagnose-no-contact", 300, 0, true)]
    [InlineData("diagnose-no-contact", 300, 120, false)]
    [InlineData("diagnose-link-ok", 300, 120, true)]
    [InlineData("diagnose-link-ok", 300, 0, false)]
    public void DiagnoseVerdictsNeedTheNumbersThatBackThem(
        string code, long frames, long withContact, bool truthful)
    {
        var block = $$"""{ "frames": {{frames}}, "framesWithContact": {{withContact}} }""";
        var severity = code == "diagnose-link-ok" ? "info" : "high";
        var json = Build(Verdict(severity, code), diagnoseBlock: block);

        var problems = ReportSelfCheck.Verify(json);
        Assert.Equal(truthful, !problems.Any(p => p.Code == code));
    }

    [Fact]
    public void ADiagnoseVerdictWithoutItsBlockIsReported()
    {
        var json = Build(Verdict("high", "diagnose-no-frames"));
        Assert.Single(ReportSelfCheck.Verify(json), p => p.Code == "diagnose-no-frames");
    }

    [Fact]
    public void AVerdictWithNoRuleIsCalledOutRatherThanIgnored()
    {
        // An unknown code means this checker is behind the analyser - a note, not a failure. Treating it as a
        // failure made honest reports look broken, which is worse than being a rule short.
        var json = Build(Verdict("high", "some-new-verdict"), capturing: true);

        Assert.Empty(ReportSelfCheck.Verify(json));

        var problems = ReportSelfCheck.Verify(json, out var unknown);
        Assert.Empty(problems);
        Assert.Equal("some-new-verdict", Assert.Single(unknown).Code);
    }
}
