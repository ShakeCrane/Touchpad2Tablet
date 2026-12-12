using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// One empty frame in the middle of a stroke must not become a click. The lift waits briefly for the contact to
/// come back - but only in touch-clicks mode, where an up/down pair is audible in the score.
/// </summary>
public class LiftDebounceTests
{
    [Fact]
    public void TouchClicksModeWaitsBeforeLifting()
    {
        Assert.True(LiftDebounce.Applies(tipDownOnContact: true));
    }

    [Fact]
    public void MoveOnlyModeLiftsImmediately()
    {
        // no click to lose, and any delay here is latency the player can feel
        Assert.False(LiftDebounce.Applies(tipDownOnContact: false));
    }

    [Fact]
    public void TheWaitIsShortEnoughToHideInsideTwoFrames()
    {
        // 120 Hz gives ~8.3 ms per frame; two of them fit inside the window, a third does not
        Assert.InRange(LiftDebounce.ConfirmationMilliseconds, 10, 20);
    }

    [Fact]
    public void AContactThatComesBackCancelsTheLift()
    {
        // the frame arrives 6 ms after the deferred lift: it must NOT have been confirmed yet
        Assert.False(LiftDebounce.Confirmed(deferredAtTick: 1_000, nowTick: 1_006));
    }

    [Fact]
    public void WithoutAContactTheLiftHappensAtTheBoundary()
    {
        Assert.False(LiftDebounce.Confirmed(1_000, 1_000 + LiftDebounce.ConfirmationMilliseconds - 1));
        Assert.True(LiftDebounce.Confirmed(1_000, 1_000 + LiftDebounce.ConfirmationMilliseconds));
    }

    [Fact]
    public void NoPendingLiftNeverConfirms()
    {
        Assert.False(LiftDebounce.Confirmed(long.MinValue, 60_000));
    }
}
