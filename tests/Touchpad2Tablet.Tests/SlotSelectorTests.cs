using System.Linq;
using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The rule that decides which contact slots a raw report belongs to used to live inside a method that also calls
/// native HID routines, so the only way to check it was to plug in a real touchpad. It is exactly the rule that broke
/// on composite devices - a mouse collection in the same descriptor declares a second report id.
/// </summary>
public class SlotSelectorTests
{
    [Fact]
    public void AReportIdThatMatchesIsUsedDirectly()
    {
        var (kind, id) = SlotSelector.Decide(new byte[] { 1, 5, 9 }, 5);

        Assert.Equal(SlotMatch.Direct, kind);
        Assert.Equal(5, id);
    }

    [Fact]
    public void ASingleDeclaredIdMeansTheBufferOmitsIt()
    {
        // the buffer's first byte is not a report id at all; with one declared id the decoder prepends it
        var (kind, id) = SlotSelector.Decide(new byte[] { 7 }, 0x42);

        Assert.Equal(SlotMatch.Prepend, kind);
        Assert.Equal(7, id);
    }

    [Fact]
    public void ACompositeDeviceWithNoMatchIsRefused()
    {
        // two declared ids and neither matches: guessing would read every HidP value at the wrong offset
        var (kind, _) = SlotSelector.Decide(new byte[] { 1, 2 }, 0x42);

        Assert.Equal(SlotMatch.None, kind);
    }

    [Fact]
    public void NoSlotsAtAllIsRefused()
    {
        var (kind, _) = SlotSelector.Decide(System.Array.Empty<byte>(), 1);

        Assert.Equal(SlotMatch.None, kind);
    }

    [Fact]
    public void ARepeatedIdCountsAsOne()
    {
        // three slots under one report id is a normal multi-contact descriptor
        var (kind, id) = SlotSelector.Decide(new byte[] { 3, 3, 3 }, 0x99);

        Assert.Equal(SlotMatch.Prepend, kind);
        Assert.Equal(3, id);
    }

    [Fact]
    public void AMissingFirstByteIsTreatedAsNoMatch()
    {
        var (kind, id) = SlotSelector.Decide(new byte[] { 4 }, null);

        Assert.Equal(SlotMatch.Prepend, kind);
        Assert.Equal(4, id);
    }
}
