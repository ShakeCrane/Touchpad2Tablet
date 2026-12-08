using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Frame assembly decides whether a touchpad produces any pointer at all, and it is where other vendors'
/// hardware used to fall over: a hybrid-mode device reports one contact per frame on whichever link happens
/// to be in range, so taking slots in link order silently dropped the real contact. These tests pin the
/// rules that were fixed for that case.
/// </summary>
public class TouchpadFrameAssemblyTests
{
    private static (TouchPoint Point, bool Active) Slot(uint id, ushort x, bool active) =>
        (new TouchPoint(id, x, 0), active);

    [Fact]
    public void AContactOnALaterLinkStillProducesAPoint()
    {
        // Contact count says one finger; the finger is reported on the second link, not the first.
        var frames = new ContactFrames();
        var frame = frames.Push(1, null, new List<(TouchPoint, bool)>
        {
            Slot(0, 100, active: false),
            Slot(7, 900, active: true)
        });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(7u, frame.Points[0].Id);
        Assert.Equal(1u, frame.ContactCount);
    }

    [Fact]
    public void TwoActiveContactsInOneFrameAreBothKept()
    {
        var frames = new ContactFrames();
        var frame = frames.Push(2, null, new List<(TouchPoint, bool)>
        {
            Slot(1, 10, active: true),
            Slot(2, 20, active: true)
        });

        Assert.NotNull(frame);
        Assert.Equal(2, frame!.Points.Count);
        Assert.Equal(2u, frame.ContactCount);
    }

    [Fact]
    public void LiftingReportsAnEmptyFrameWithTheContactCount()
    {
        var frames = new ContactFrames();
        var frame = frames.Push(0, null, new List<(TouchPoint, bool)>());

        Assert.NotNull(frame);
        Assert.Empty(frame!.Points);
        Assert.Equal(0u, frame.ContactCount);
    }

    [Fact]
    public void ADuplicateContactIdIsRejectedRatherThanPretended()
    {
        var frames = new ContactFrames();
        var frame = frames.Push(2, null, new List<(TouchPoint, bool)>
        {
            Slot(5, 10, active: true),
            Slot(5, 20, active: true)
        });

        Assert.NotNull(frame);
        Assert.Empty(frame!.Points);
    }

    [Fact]
    public void ContactsSplitAcrossFramesAreAssembled()
    {
        // Hybrid mode: the device promises two contacts, then delivers them one frame at a time.
        var frames = new ContactFrames();
        var first = frames.Push(2, null, new List<(TouchPoint, bool)> { Slot(1, 10, active: true) });
        Assert.Null(first);

        var second = frames.Push(2, null, new List<(TouchPoint, bool)>
        {
            Slot(0, 0, active: false),
            Slot(2, 30, active: true)
        });

        Assert.NotNull(second);
        Assert.Equal(2, second!.Points.Count);
        Assert.Contains(second.Points, p => p.Id == 1);
        Assert.Contains(second.Points, p => p.Id == 2);
    }

    [Fact]
    public void AnImpossibleContactCountResetsInsteadOfAccumulating()
    {
        var frames = new ContactFrames();
        var frame = frames.Push(200, null, new List<(TouchPoint, bool)> { Slot(1, 10, active: true) });

        Assert.NotNull(frame);
        Assert.Empty(frame!.Points);
        Assert.Equal(0u, frame.ContactCount);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1487, 65535)]
    public void AxisValuesMapOntoTheFullNormalisedRange(int raw, ushort expected)
    {
        // 2808:0222 reports a logical range of 0..1487, not the 0..4680 of an integrated panel.
        var axis = new TouchpadDevice.Axis(1, 0x30, 0, 1487, 0, 11760, 0x11, -3);

        Assert.Equal(expected, TouchpadNative.NormalizeAxis((uint)raw, axis));
    }

    [Fact]
    public void ASignedAxisIsDecodedAsATwoComplementValue()
    {
        var axis = new TouchpadDevice.Axis(1, 0x30, -100, 100, 0, 10, 0x11, -1, 0, 16);

        // -100 and +100 are the extremes; the raw values are two-complement 16 bit.
        Assert.Equal(0, TouchpadNative.NormalizeAxis(unchecked((uint)(ushort)-100), axis));
        Assert.Equal(65535, TouchpadNative.NormalizeAxis(100, axis));
        Assert.Equal(32768, TouchpadNative.NormalizeAxis(0, axis));
    }
}
