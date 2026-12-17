using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class GameDriverAdviceTests
{
    private static DiagnosticFacts Waiting(params string[] games) => new()
    {
        WaitingForGames = RecommendedSettings.DriversForGames(games, null),
        OutputBackend = "tablet", EffectiveBackend = "tablet", Route = "auto",
        ActivationMode = ActivationPolicy.Whitelist, DevicesAccepted = 1, PenDriver = "missing"
    };

    private static string Draft(DiagnosticFacts facts) => Uri.UnescapeDataString(
        IssueDraft.Build(new Version(1, 24), 26100, null, null, facts, false, false, IssueDraft.Diagnosis(facts)));

    [Theory]
    [InlineData("osu!.exe", true, true)]
    [InlineData("OSU!", true, true)]
    [InlineData("C:/Games/osu!/osu!.exe", true, false)]
    [InlineData("C:/Games/osulazer/current/osu!.exe", false, true)]
    [InlineData("estella.exe", true, false)]
    [InlineData(" ", false, false)]
    public void OnlyRelevantDriversAppear(string game, bool pen, bool tablet)
    {
        var facts = Waiting(game);
        Assert.Equal(new DriverNeeds(pen, tablet), facts.WaitingForGames);
        var draft = Draft(facts);
        Assert.Equal(pen, draft.Contains("VMulti=missing"));
        Assert.Equal(tablet, draft.Contains("USB/IP=missing"));
        Assert.DoesNotContain("tablet->tablet", draft);
        var findings = DiagnosticAnalyzer.Analyze(facts);
        Assert.Equal(pen, findings.Any(f => f.Code == "pen-missing"));
        Assert.Equal(tablet, findings.Any(f => f.Code == "driver-missing"));
    }

    [Fact]
    public void PerEditionAndPathOverridesDetermineDriverRequirements()
    {
        var map = new Dictionary<string, string> { ["osu-lazer"] = "vmulti" };
        Assert.Equal(new DriverNeeds(true, false), RecommendedSettings.DriversForGames(["osu!.exe"], map));
        map["osu-stable"] = map["osu-lazer"] = "tablet";
        Assert.Equal(new DriverNeeds(false, true), RecommendedSettings.DriversForGames(["osu!.exe"], map));
        var file = "C:/Games/osu!/osu!.exe";
        map[RecommendedSettings.ProfileKey(file)] = "vmulti";
        Assert.Equal(new DriverNeeds(true, false), RecommendedSettings.DriversForGames([file], map));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("conflict")]
    [InlineData("unavailable")]
    public void PenDiagnosticsAgreeAcrossSurfaces(string state)
    {
        var facts = Waiting("inari.exe") with { PenDriver = state };
        Assert.Equal("pen-" + state, IssueDraft.Diagnosis(facts));
        Assert.Contains(DiagnosticAnalyzer.Analyze(facts), finding => finding.Code == "pen-" + state);
        Assert.DoesNotContain("USB/IP", Draft(facts));
    }

    [Fact]
    public void SetupDraftTracksIndependentFailuresAndRecovery()
    {
        var state = new DriverSetupState();
        var both = Waiting("osu!.exe");
        state.PenFailure = DriverSetup.FromDevconExit(2);
        state.TabletFailure = DriverSetup.FromTabletExit(12029);
        Assert.Same(state.TabletFailure, state.ForDraft(both));
        Assert.Same(state.PenFailure, state.ForDraft(Waiting("inari.exe")));
        state.PenFailure = DriverSetup.FromDevconExit(1);
        Assert.Same(state.PenFailure, state.ForDraft(both));
        state.PenFailure = null;
        Assert.Same(state.TabletFailure, state.ForDraft(both));
        state.TabletFailure = null;
        Assert.Null(state.ForDraft(both));
    }

    [Fact]
    public void InvalidInstallerCommandIsReportableWithoutAPenGame()
    {
        var idle = Waiting("osu-lazer") with { UsbIpClientFound = true };
        var state = new DriverSetupState { PenFailure = DriverSetup.FromArguments(["--setup-result=20008"]) };
        Assert.False(idle.NeedsPen);
        Assert.Equal(3, state.ForDraft(idle)?.Exit);
        Assert.Null(state.ForDraft(idle with { ServiceActive = true }));
        Assert.Null(state.ForDraft(idle with { LastInputError = "private" }));
        Assert.Null(state.ForDraft(idle with { PenDriver = "ready" }));
    }

    [Fact]
    public void InstallerErrorCannotReplaceANewerInputFailure()
    {
        var setup = new DriverSetup(true, SetupProblem.Download);
        var facts = Waiting("inari.exe");
        Assert.True(setup.AppliesTo(facts));
        Assert.False(setup.AppliesTo(Waiting("osu-lazer")));
        Assert.False(setup.AppliesTo(facts with { PenDriver = "ready" }));
        Assert.False(setup.AppliesTo(facts with { RegistrationAttempted = true }));
        Assert.False(setup.AppliesTo(facts with { DeviceRemoved = true }));
        var failed = facts with { LastInputError = "private" };
        Assert.False(setup.AppliesTo(failed));
        Assert.Equal("input-error", IssueDraft.Diagnosis(failed));
        Assert.DoesNotContain("private", Draft(failed));
        Assert.False(new DriverSetup(false, SetupProblem.Download).AppliesTo(facts));
    }

    [Fact]
    public void KeepTabletFallbackEvidenceEvenWhenNoGameRequestsPenDirectly()
    {
        var now = Waiting("osu-lazer") with { PenDriver = "ready", UsbIpUnresponsive = true };
        var last = now with { WaitingForGames = null, EffectiveBackend = "vmulti",
            ServiceActive = true, Capturing = true, OutputConnected = true, PenWrites = 0 };
        Assert.True(IssueDraft.CanUsePrevious(now, last, true));
        Assert.Contains("tablet->vmulti", Draft(last));
        Assert.Contains("VMulti=ready", Draft(last));
        Assert.Contains("USB/IP=unresponsive", Draft(last));
    }

    [Theory]
    [InlineData("inari.exe", "C:/A/Inari.exe", "tablet")]
    [InlineData("osu-lazer", "D:/B/osu-lazer.exe", "vmulti")]
    public void RememberedPathStillAppliesThroughNameRules(string name, string file, string backend)
    {
        var key = RecommendedSettings.ProfileKey(file);
        var map = new Dictionary<string, string> { [key] = backend };
        Assert.Equal(new DriverNeeds(true, true), RecommendedSettings.DriversForGames([name], map));
        Assert.Equal(new DriverNeeds(false, false), RecommendedSettings.DriversForGames([], map));
        Assert.Equal(new DriverNeeds(true, false), RecommendedSettings.DriversForGames(["other.exe"], map));
        Assert.Equal(new DriverNeeds(true, false), RecommendedSettings.DriversForGames(["D:/Other/Inari.exe"], map));
        map.Clear();
        Assert.NotEqual(new DriverNeeds(true, true), RecommendedSettings.DriversForGames([name], map));
    }

    [Fact]
    public void NewInputFailuresSupersedeLastGame()
    {
        var now = Waiting("inari.exe") with { PenDriver = "ready" };
        var last = now with { WaitingForGames = null, OutputBackend = "vmulti", EffectiveBackend = "vmulti",
            ServiceActive = true, Capturing = true, OutputConnected = true, PenWrites = 60 };
        Assert.False(IssueDraft.CanUsePrevious(now with { LastInputError = "new" }, last, true));
        Assert.True(IssueDraft.CanUsePrevious(now with { LastInputError = "same" }, last with { LastInputError = "same" }, true));
        Assert.False(IssueDraft.CanUsePrevious(now with { ReceiverStartupError = "new" }, last, true));
    }

    [Fact]
    public void RecentCaptureIsKeptOnlyWhileRelevant()
    {
        var now = Waiting("osu!") with { PenDriver = "ready" };
        var last = now with { WaitingForGames = null, OutputBackend = "vmulti", EffectiveBackend = "vmulti",
            ServiceActive = true, Capturing = true, OutputConnected = true, PenWrites = 60, UsbIpClientFound = true };
        Assert.False(IssueDraft.CanUsePrevious(now, last, true));
        Assert.True(IssueDraft.CanUsePrevious(now, last with { PenWrites = 0 }, true));
        now = now with { UsbIpClientFound = true };
        Assert.True(IssueDraft.CanUsePrevious(now, last, true));
        Assert.False(IssueDraft.CanUsePrevious(now with { PenDriver = "conflict" }, last, true));
        Assert.False(IssueDraft.CanUsePrevious(now with { EmergencyPaused = true }, last, true));
        Assert.False(IssueDraft.CanUsePrevious(now with { TestListening = true }, last, true));
        Assert.False(IssueDraft.CanUsePrevious(now with { RegistrationAttempted = true }, last, true));
        Assert.False(IssueDraft.CanUsePrevious(now, last, false));
    }
}
