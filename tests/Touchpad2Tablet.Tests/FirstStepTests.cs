using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The first screen used to answer "what do I do next" three times and the answers disagreed. These pin the one
/// answer: a missing driver outranks everything, and once it is installed the advice is "open your game".
/// </summary>
public class FirstStepTests
{
    [Fact]
    public void AMissingDriverComesBeforeAnythingElse()
    {
        var step = FirstStep.Choose(driverMissing: true, backendIsTablet: true, deviceSelected: true,
            enumerationRan: true, capturing: false, foregroundApplication: "explorer.exe");

        Assert.True(step.Blocking);
        Assert.Equal(FirstStep.InstallDriver, step.ActionId);
        Assert.Contains("安装驱动", step.Sentence);
        Assert.Contains("管理员", step.Sentence);
        // With the driver missing, the sentence must be about installing - not the "you are all set" wording that
        // belongs to the state where the driver is already there. (The old form of this assertion deleted the phrase
        // it was looking for and could never fail.)
        Assert.DoesNotContain("已经准备好了", step.Sentence);
        Assert.Contains("装完", step.Sentence);
    }

    [Fact]
    public void AFallbackBackendWithNoDriverSaysHowToInstallIt()
    {
        var step = FirstStep.Choose(true, backendIsTablet: false, deviceSelected: true, enumerationRan: true,
            capturing: false, foregroundApplication: "osu!lazer.exe");

        // VMulti is not a way around installing a driver - it has its own, and pretending otherwise sent the player
        // into a game that could not receive anything.
        Assert.True(step.Blocking);
        Assert.Equal(FirstStep.OpenAdvanced, step.ActionId);
        Assert.Contains("高级设置", step.Sentence);
    }

    [Fact]
    public void NoTouchpadIsABlockingProblemWithAButton()
    {
        var step = FirstStep.Choose(false, true, deviceSelected: false, enumerationRan: true, false, null);

        Assert.True(step.Blocking);
        Assert.Equal(FirstStep.PickDevice, step.ActionId);
    }

    [Fact]
    public void BeforeEnumerationItDoesNotAccuseTheMachine()
    {
        var step = FirstStep.Choose(false, true, deviceSelected: false, enumerationRan: false, false, null);

        Assert.False(step.Blocking);
        Assert.Contains("正在查找", step.Sentence);
    }

    [Fact]
    public void CapturingMeansThereIsNothingToDo()
    {
        var step = FirstStep.Choose(false, true, true, true, capturing: true, foregroundApplication: "osu!lazer.exe");

        Assert.False(step.Blocking);
        Assert.Null(step.ActionId);
        Assert.Contains("已经在输出", step.Sentence);
    }

    [Fact]
    public void AGameOutsideTheWhitelistIsNamed()
    {
        var step = FirstStep.Choose(false, true, true, true, capturing: false,
            foregroundApplication: "SomeGame-Win64-Shipping.exe");

        Assert.Contains("SomeGame-Win64-Shipping.exe", step.Sentence);
        Assert.Equal(FirstStep.AddYourGame, step.ActionId);
        Assert.False(step.Blocking);
    }

    [Fact]
    public void WithNothingInFrontTheAdviceIsToOpenOsu()
    {
        var step = FirstStep.Choose(false, true, true, true, capturing: false, foregroundApplication: null);

        Assert.Contains("osu!", step.Sentence);
        Assert.False(step.Blocking);
    }
}
