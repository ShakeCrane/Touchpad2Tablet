using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A touchpad has no hover state, so a dropped frame stream mid-contact would leave the pen pressed forever. The
/// rule is "one second without a frame lifts it" - and the boundary is what these tests hold the code to.
/// </summary>
public class StaleContactTests
{
    [Fact]
    public void AFreshContactIsLeftAlone()
    {
        Assert.False(StaleContact.Due(penWrites: 10, lastWriteTick: 1_000, nowTick: 1_500));
    }

    [Fact]
    public void OneTickBeforeTheThresholdItIsStillFine()
    {
        Assert.False(StaleContact.Due(penWrites: 10, lastWriteTick: 1_000,
            nowTick: 1_000 + StaleContact.StaleMilliseconds - 1));
    }

    [Fact]
    public void AtTheThresholdThePenMustLift()
    {
        Assert.True(StaleContact.Due(penWrites: 10, lastWriteTick: 1_000,
            nowTick: 1_000 + StaleContact.StaleMilliseconds));
    }

    [Fact]
    public void ASessionThatNeverWroteHasNothingToLift()
    {
        // e.g. listen-only or idle: no pen was ever pressed, so the watchdog must stay silent
        Assert.False(StaleContact.Due(penWrites: 0, lastWriteTick: 0, nowTick: 60_000));
    }

    [Fact]
    public void TheThresholdIsOneSecond()
    {
        Assert.Equal(1000, StaleContact.StaleMilliseconds);
    }
}
