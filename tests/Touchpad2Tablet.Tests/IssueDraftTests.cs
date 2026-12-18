using System;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class IssueDraftTests
{
    [Fact]
    public void SharedDriverOnlyReportsActivitySinceTheLastGameSwitch()
    {
        var first = new DiagnosticFacts { Game = "osu-stable", CaptureSeconds = 22, RawReports = 21,
            FramesDecoded = 20, PenWrites = 18, GateSuppressed = 3, GateAtPen = -1, TabletQueueDrops = 2 };
        var next = first with { Game = "estella", CaptureSeconds = 25, RawReports = 23 };
        var report = next.SinceGameSwitch(first);
        Assert.Equal("estella", report.Game);
        Assert.Equal(3, report.CaptureSeconds);
        Assert.Equal(2, report.RawReports);
        Assert.Equal(0, report.FramesDecoded);
        Assert.Equal(0, report.PenWrites);
        Assert.Equal(0, report.GateSuppressed);
        Assert.Equal(-1, report.GateAtPen);
        Assert.Equal(0, report.TabletQueueDrops);
        Assert.Equal(1, (next with { PenWrites = 19 }).SinceGameSwitch(first).PenWrites);
    }

    [Theory]
    [InlineData("missing", "pen-missing")]
    [InlineData("conflict", "pen-conflict")]
    [InlineData("unavailable", "pen-unavailable")]
    public void PenSetupIsActionable(string state, string expected) =>
        Assert.Equal(expected, IssueDraft.Diagnosis(new DiagnosticFacts { EffectiveBackend = "vmulti", PenDriver = state }));

    [Fact]
    public void ObservationCannotHideRemovalOrRegistrationFailure()
    {
        var ok = new DiagnosticFinding(DiagnosticAnalyzer.Info, "test-ok", "ok");
        var failed = new DiagnosticFinding(DiagnosticAnalyzer.High, "test-failed", "failed");
        var facts = new DiagnosticFacts { DeviceRemoved = true };
        Assert.Equal("removed", IssueDraft.Diagnosis(facts, ok));
        Assert.Equal("removed", IssueDraft.Diagnosis(facts, failed));
        Assert.Equal("registration", IssueDraft.Diagnosis(new DiagnosticFacts { RegistrationAttempted = true }, failed));
        Assert.Equal("test-failed", IssueDraft.Diagnosis(new DiagnosticFacts(), failed));
    }

    [Fact]
    public void NoProfileOrDriverNeeded()
    {
        Assert.Contains("estella.exe", RecommendedSettings.Whitelist);
        var f = new DiagnosticFacts { OutputBackend = "tablet", ForegroundApplication = "secret",
            Game = "secret", Route = "secret", PenDriver = "secret",
            LastInputError = "secret", ReceiverStartupError = "secret", ActivationMode = "secret",
            EffectiveBackend = "secret", FirstRejectionReason = "secret" };
        var url = IssueDraft.Build(new Version(1,17), 26100, null, null, f, false, false, "secret&body=x");
        Assert.DoesNotContain("secret", url);
        Assert.Contains("USB/IP=missing", Uri.UnescapeDataString(url));
        Assert.DoesNotContain("frames=", url);
        Assert.True(url.Length < 1900);
    }

    [Fact]
    public void RepairAndLastCaptureAreExplicit()
    {
        var f = new DiagnosticFacts { OutputBackend = "tablet", EffectiveBackend = "vmulti",
            Game = "estella", Route = "override", PenDriver = "ready", NoMatchingSlots = 3,
            Capturing = true, RawReports = 234, FramesDecoded = 125, PenWrites = 60 };
        var url = IssueDraft.Build(new Version(1,17), 26100, 0x1234, 0x42, f, true, true, "decode-failed");
        var draft = Uri.UnescapeDataString(url);
        foreach (var value in new[] { "estella", "override", "VMulti=ready", "slots=3", "1234:0042", "decode-failed", "USB/IP=unresponsive", "Last capture",
            "tablet->vmulti", "raw=234", "frames=125", "writes=60" })
            Assert.Contains(value, draft);
    }

    [Theory]
    [InlineData("all", 2, "vmulti", 1, true)]
    [InlineData("game", 1, "vmulti", 1, false)]
    [InlineData("fallback", 1, "vmulti", 1, true)]
    [InlineData("SECRET", 2, "vmulti", 1, false)]
    [InlineData("index", 2, "tablet", 1, false)]
    [InlineData("primary", 2, "vmulti", 0, false)]
    public void OnlyRelevantDisplayModesAreShared(string mode, int monitors, string backend, int writes, bool shared)
    {
        var facts = new DiagnosticFacts { Capturing = true, PenWrites = writes, EffectiveBackend = backend,
            DisplayRoute = mode, MonitorCount = monitors };
        var text = Uri.UnescapeDataString(IssueDraft.Build(new Version(1, 22), 26100, null, null, facts, false, false, "input"));
        Assert.Equal(shared, text.Contains("display="));
        Assert.DoesNotContain("SECRET", text);
    }

    [Theory]
    [InlineData("vmulti", "game", true)]
    [InlineData("vmulti", "index", false)]
    [InlineData("tablet", "game", false)]
    public void LastCaptureOnlySharesApplicableDisplayAndShortcutEvidence(string backend, string route, bool follow)
    {
        var last = new DiagnosticFacts
        {
            Capturing = true, ServiceActive = true, PenWrites = 10, OutputConnected = true,
            EffectiveBackend = backend, OutputBackend = backend, DisplayRoute = route, FollowsGameDisplay = true,
            HotkeyAvailable = false, HotkeyError = 1409, GateSuppressed = -1,
            ForegroundApplication = "C:/Users/Private/unrelated.exe"
        };
        string Draft(DiagnosticFacts facts) => Uri.UnescapeDataString(IssueDraft.Build(
            new Version(1, 27), 26100, 1, 2, facts, true, false, IssueDraft.Diagnosis(facts)));
        var text = Draft(last);
        Assert.Contains("hotkeyError=1409", text);
        Assert.DoesNotContain("Private", text);
        Assert.DoesNotContain("suppressed=", text);
        Assert.Equal(follow, text.Contains("follow=True"));
        Assert.DoesNotContain("hotkeyError=", Draft(last with { HotkeyAvailable = true }));
        Assert.Contains("suppressed=3", Draft(last with { GateAvailable = true, GateSuppressed = 3 }));
    }

    [Fact]
    public void GraceCanUseTheLastGameButCannotHideCurrentErrors()
    {
        var last = new DiagnosticFacts { Capturing = true, ServiceActive = true, OutputBackend = "vmulti",
            HotkeyAvailable = false, HotkeyError = 1409, PenDriver = "ready" };
        var current = last with { HotkeyAvailable = true, HotkeyError = 0 };
        Assert.False(IssueDraft.CanUsePrevious(current, last, true));
        Assert.True(IssueDraft.CanUsePrevious(current, last, true, leavingGame: true));
        Assert.False(IssueDraft.CanUsePrevious(current with { OutputFailure = OutputFault.PenWrite }, last, true, leavingGame: true));
        Assert.False(IssueDraft.CanUsePrevious(current with { DeviceRemoved = true }, last, true, leavingGame: true));
        Assert.False(IssueDraft.CanUsePrevious(current with { TestListening = true }, last, true, leavingGame: true));
        Assert.False(IssueDraft.CanUsePrevious(current with { LastInputError = "new" }, last, true, leavingGame: true));
    }
}
