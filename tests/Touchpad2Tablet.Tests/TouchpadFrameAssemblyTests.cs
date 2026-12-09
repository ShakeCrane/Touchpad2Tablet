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
    public void ADuplicateContactIdKeepsTheFirstContact()
    {
        // Some vendors report contact id 0 for everything. Dropping the frame hid the contact entirely;
        // the first one is kept instead.
        var frames = new ContactFrames();
        var frame = frames.Push(2, null, new List<(TouchPoint, bool)>
        {
            Slot(5, 10, active: true),
            Slot(5, 20, active: true)
        });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(10, frame.Points[0].X);
        Assert.Equal(1u, frames.DuplicateContactsIgnored);
    }

    [Fact]
    public void AHybridReportIsDeliveredImmediatelyAndTheNextOneFollows()
    {
        // Hybrid mode sends one contact per report while still claiming two. Holding a frame back for the
        // other report lost the contact whenever the scan time changed in between; each report now stands
        // on its own.
        var frames = new ContactFrames();

        var first = frames.Push(2, 1000, new List<(TouchPoint, bool)> { Slot(1, 10, active: true) });
        Assert.NotNull(first);
        Assert.Single(first!.Points);
        Assert.Equal(1u, first.ContactCount);

        var second = frames.Push(2, 1001, new List<(TouchPoint, bool)>
        {
            Slot(1, 10, active: false),
            Slot(2, 30, active: true)
        });
        Assert.NotNull(second);
        Assert.Single(second!.Points);
        Assert.Equal(2u, second.Points[0].Id);
    }

    [Fact]
    public void AContactIsReportedEvenWhenTheDeviceClaimsZeroContacts()
    {
        // Several vendors only set ContactCount for multi-touch gestures. Reporting 0 while a finger is down
        // used to be turned into an empty frame, so the pointer never moved at all.
        var frames = new ContactFrames();
        var frame = frames.Push(0, null, new List<(TouchPoint, bool)> { Slot(3, 500, active: true) });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(1u, frame.ContactCount);
    }

    [Fact]
    public void AnUnderReportedCountDoesNotDropAContact()
    {
        // The count lags the slots by one: two contacts are in range, the device says one.
        var frames = new ContactFrames();
        var frame = frames.Push(1, null, new List<(TouchPoint, bool)>
        {
            Slot(1, 10, active: true),
            Slot(2, 20, active: true)
        });

        Assert.NotNull(frame);
        Assert.Equal(2, frame!.Points.Count);
        Assert.Equal(2u, frame.ContactCount);
    }

    [Fact]
    public void AnImpossibleContactCountDoesNotDiscardTheContact()
    {
        // The count is advisory: a garbage value is recorded, but the contact that is in range is still
        // reported, because the count was never what decided whether a pen exists.
        var frames = new ContactFrames();
        var frame = frames.Push(200, null, new List<(TouchPoint, bool)> { Slot(1, 10, active: true) });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(1u, frame.ContactCount);
        Assert.Equal(1, frames.ImpossibleCounts);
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
