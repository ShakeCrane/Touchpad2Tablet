using System;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class IssueDraftTests
{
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
}
