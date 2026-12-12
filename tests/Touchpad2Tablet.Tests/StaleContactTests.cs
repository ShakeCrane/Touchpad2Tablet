using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A resting finger sends no frames, so "quiet for a second" must not lift the pen - that ends a click the player
/// is still making. Only a silence long enough to be abandoned lifts it.
/// </summary>
public class StaleContactTests
{
    [Fact]
    public void AFreshContactIsLeftAlone()
    {
        Assert.Equal(StaleContactAction.None, StaleContact.Decide(penWrites: 10, idleMilliseconds: 500));
    }

    [Fact]
    public void ASessionThatNeverWroteHasNothingToLift()
    {
        Assert.Equal(StaleContactAction.None, StaleContact.Decide(penWrites: 0, idleMilliseconds: 60_000));
    }

    [Fact]
    public void OneSecondOfSilenceIsOnlyWorthANote()
    {
        // this used to lift the pen, which is exactly what made a held aim release itself
        Assert.Equal(StaleContactAction.Note, StaleContact.Decide(10, StaleContact.NoteMilliseconds));
        Assert.Equal(StaleContactAction.Note, StaleContact.Decide(10, 5_000));
    }

    [Fact]
    public void AnAbandonedContactIsReleased()
    {
        Assert.Equal(StaleContactAction.Release, StaleContact.Decide(10, StaleContact.ReleaseMilliseconds));
        Assert.Equal(StaleContactAction.Note, StaleContact.Decide(10, StaleContact.ReleaseMilliseconds - 1));
    }

    [Fact]
    public void TheNoteTierIsASecondAndTheReleaseTierIsFarLonger()
    {
        Assert.Equal(1000, StaleContact.NoteMilliseconds);
        Assert.True(StaleContact.ReleaseMilliseconds >= 10_000,
            "the release tier has to be long enough that a resting finger never reaches it");
    }

    [Fact]
    public void TheOlderSingleThresholdCallOnlyFiresOnRelease()
    {
        Assert.False(StaleContact.Due(penWrites: 10, lastWriteTick: 1_000, nowTick: 2_500));
        Assert.True(StaleContact.Due(10, 1_000, 1_000 + StaleContact.ReleaseMilliseconds));
    }
}
