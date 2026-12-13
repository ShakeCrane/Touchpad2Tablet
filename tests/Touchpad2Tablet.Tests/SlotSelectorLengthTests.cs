using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The prepend path is the only place in the program that can turn "no touch happened" into a click: a byte is invented
/// for a report that did not carry an id, and the result is decoded as a frame. It used to fire for any buffer whose
/// first byte happened not to be a known id.
/// </summary>
public class SlotSelectorLengthTests
{
    private static readonly byte[] OneId = { 7 };

    [Fact]
    public void ASingleIdIsPrependedOnlyWhenTheBufferIsExactlyOneByteShort()
    {
        var (kind, id) = SlotSelector.Decide(OneId, firstByte: 0x42, rawLength: 8, declaredLength: 9);

        Assert.Equal(SlotMatch.Prepend, kind);
        Assert.Equal(7, id);
    }

    [Fact]
    public void ABufferOfTheRightLengthIsNotSilentlyShifted()
    {
        // same bytes as a real report, first byte just is not a known id: guessing would shift the whole frame by one
        var (kind, _) = SlotSelector.Decide(OneId, firstByte: 0x42, rawLength: 9, declaredLength: 9);

        Assert.Equal(SlotMatch.None, kind);
    }

    [Fact]
    public void AShortBufferIsRefused()
    {
        var (kind, _) = SlotSelector.Decide(OneId, firstByte: 0x42, rawLength: 3, declaredLength: 9);

        Assert.Equal(SlotMatch.None, kind);
    }

    [Fact]
    public void ALongBufferIsRefused()
    {
        var (kind, _) = SlotSelector.Decide(OneId, firstByte: 0x42, rawLength: 20, declaredLength: 9);

        Assert.Equal(SlotMatch.None, kind);
    }

    [Fact]
    public void TheOldTwoArgumentFormStillWorksForCallersWithoutLengths()
    {
        // kept for tests and for any caller that genuinely does not know the descriptor length
        var (kind, _) = SlotSelector.Decide(OneId, firstByte: 0x42);

        Assert.Equal(SlotMatch.Prepend, kind);
    }
}
