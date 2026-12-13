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
        bool capturing = true) =>
        FirstStep.Choose(driverMissing: false, backendIsTablet: tablet, deviceSelected: true, enumerationRan: true,
            capturing: capturing, foregroundApplication: foreground, tipDownOnContact: true,
            foregroundMatchesRules: true, foregroundIsSelf: false, deviceRemoved: false,
            osuInWhitelist: osuInWhitelist);

    [Fact]
    public void StableWithTheTabletBackendIsToldToSwitch()
    {
        var step = Advice(tablet: true, foreground: "osu!.exe");

        Assert.Contains("osu!stable", step.Sentence);
        Assert.Contains("VMulti", step.Sentence);
        Assert.True(step.Blocking);
        Assert.Equal(FirstStep.SwitchToVirtualPen, step.ActionId);
    }

    [Fact]
    public void LazerWithTheTabletBackendIsFine()
    {
        var step = Advice(tablet: true, foreground: "osu!lazer.exe");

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
}
