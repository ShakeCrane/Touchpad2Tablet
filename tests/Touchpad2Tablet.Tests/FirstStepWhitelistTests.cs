using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The first screen used to claim "不在白名单里" purely because capture had not started - a guess dressed up as a
/// fact. When the foreground program really is whitelisted, the advice must say so and point at the diagnostics page
/// instead of telling the player to add a program that is already there.
/// </summary>
public class FirstStepWhitelistTests
{
    private static FirstStepAdvice Advice(bool matchesRules) =>
        FirstStep.Choose(driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
            capturing: false, foregroundApplication: "osu!lazer.exe", tipDownOnContact: false,
            foregroundMatchesRules: matchesRules);

    [Fact]
    public void AWhitelistedProgramIsNotDescribedAsMissing()
    {
        var step = Advice(matchesRules: true);

        Assert.DoesNotContain("不在白名单里", step.Sentence);
        Assert.Contains("已经在白名单里", step.Sentence);
        Assert.Contains("诊断", step.Sentence);
    }

    [Fact]
    public void AWhitelistedProgramOffersNoAddButton()
    {
        // adding what is already in the list is the wrong next action
        Assert.Null(Advice(matchesRules: true).ActionId);
    }

    [Fact]
    public void AnUnlistedProgramStillGetsTheAddAdvice()
    {
        var step = Advice(matchesRules: false);

        Assert.Contains("不在白名单里", step.Sentence);
        Assert.Equal(FirstStep.AddYourGame, step.ActionId);
    }

    [Fact]
    public void NeitherCaseIsBlocking()
    {
        Assert.False(Advice(true).Blocking);
        Assert.False(Advice(false).Blocking);
    }
}
