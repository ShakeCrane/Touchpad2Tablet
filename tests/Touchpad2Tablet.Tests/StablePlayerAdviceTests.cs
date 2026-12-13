using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An osu! review found the worst possible answer on the first screen: with the virtual tablet backend selected and
/// osu!stable in front, the program said it was working while the game could not receive anything.
/// </summary>
public class StablePlayerAdviceTests
{
    private static FirstStepAdvice Advice(bool tablet, string? foreground, bool osuInWhitelist = true,
        bool capturing = true, string? path = null) =>
        FirstStep.Choose(driverMissing: false, backendIsTablet: tablet, deviceSelected: true, enumerationRan: true,
            capturing: capturing, foregroundApplication: foreground, tipDownOnContact: true,
            foregroundMatchesRules: true, foregroundIsSelf: false, deviceRemoved: false,
            osuInWhitelist: osuInWhitelist, foregroundPath: path);

    [Fact]
    public void StableWithTheTabletBackendIsToldToSwitch()
    {
        var step = Advice(tablet: true, foreground: "osu!", path: @"C:\Games\osu!\osu!.exe");

        Assert.Contains("osu!stable", step.Sentence);
        Assert.Contains("VMulti", step.Sentence);
        Assert.True(step.Blocking);
        Assert.Equal(Actions.SwitchToVirtualPen, step.ActionId);
    }

    [Fact]
    public void LazerWithTheTabletBackendIsFine()
    {
        var step = Advice(tablet: true, foreground: "osu!");

        Assert.DoesNotContain("不认虚拟数位板", step.Sentence);
    }

    [Fact]
    public void TheChecklistAgreesWithTheCard()
    {
        var facts = new ChecklistFacts
        {
            SelectedDeviceName = "pad",
            DeviceCount = 1,
            BackendIsTablet = true,
            ForegroundIsStable = true,
            DriverInstalled = true,
            TabletRunning = true,
            ActivationMode = "Whitelist",
            ActivationModeLabel = "白名单",
            WhitelistCount = 3,
            ReceiverAlive = true,
            TipDownOnContact = true,
            SuppressNativeMouseMove = true
        };

        var row = Assert.Single(ChecklistComposer.Compose(facts), r => r.Text.Contains("osu!stable"));

        // a problem, not a green tick
        Assert.Equal(2, row.Level);
    }

    [Fact]
    public void AnEmptyOsuEntryIsNotPromised()
    {
        var step = Advice(tablet: false, foreground: null, osuInWhitelist: false, capturing: false);

        Assert.DoesNotContain("已在白名单里", step.Sentence);
        Assert.Contains("白名单里没有 osu!", step.Sentence);
        Assert.True(step.Blocking);
    }

    [Fact]
    public void NothingInFrontStillPromisesWhenTheEntryIsThere()
    {
        var step = Advice(tablet: false, foreground: null, osuInWhitelist: true, capturing: false);

        Assert.Contains("已在白名单里", step.Sentence);
    }

    [Fact]
    public void LazerIsNotMistakenForStable()
    {
        // lazer's executable is called "osu!" - exactly the name that used to mean "stable"
        Assert.False(FirstStep.IsStable("osu!", @"C:\Users\someone\AppData\Roaming\osu\lazer\osu!.exe"));
        Assert.False(FirstStep.IsStable("osu!", @"C:\Games\osulazer\current\osu!.exe"));
    }

    [Fact]
    public void StableIsStillRecognised()
    {
        Assert.True(FirstStep.IsStable("osu!", @"C:\Games\osu!\osu!.exe"));

        // without a path the two games are indistinguishable, so the answer is "not stable" rather than a guess
        Assert.False(FirstStep.IsStable("osu!.exe"));
    }

    [Fact]
    public void ANameThatSaysNothingIsNotStable()
    {
        // a missing hint is much cheaper than a wrong instruction
        Assert.False(FirstStep.IsStable(null));
        Assert.False(FirstStep.IsStable(string.Empty));
        Assert.False(FirstStep.IsStable("chrome.exe"));
    }
}
