using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// osu! players aim with the pen and hit with the keyboard, so "the pen never presses" is the right default.
/// The problem was that nothing said so: a new player taps the pad, sees the cursor move and no click, and decides
/// the software is broken within a minute.
/// </summary>
public class MoveOnlyAdviceTests
{
    private static FirstStepAdvice Capturing(bool tipDownOnContact) =>
        FirstStep.Choose(driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
            capturing: true, foregroundApplication: "osu!lazer.exe", tipDownOnContact: tipDownOnContact);

    [Fact]
    public void MoveOnlySaysThePenWillNotPressAndHowToChangeIt()
    {
        var step = Capturing(tipDownOnContact: false);

        Assert.Contains("不会按下笔尖", step.Sentence);
        Assert.Contains("键盘", step.Sentence);
        Assert.Contains("单指接触时按下笔尖", step.Sentence);
    }

    [Fact]
    public void TouchClicksSaysThePenPresses()
    {
        var step = Capturing(tipDownOnContact: true);

        Assert.Contains("接触会按下笔尖", step.Sentence);
        Assert.DoesNotContain("键盘", step.Sentence);
    }

    [Fact]
    public void NeitherVariantIsTreatedAsABlockingProblem()
    {
        Assert.False(Capturing(false).Blocking);
        Assert.False(Capturing(true).Blocking);
    }

    [Fact]
    public void TheDefaultArgumentMatchesTheShippedDefault()
    {
        // SettingsTypes ships TipDownOnContact = false; a caller that forgets the argument must still be safe
        var withoutArgument = FirstStep.Choose(false, true, true, true, capturing: true, foregroundApplication: null);

        Assert.Contains("笔尖", withoutArgument.Sentence);
    }
}
