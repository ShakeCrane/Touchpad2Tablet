using System.Collections.Generic;
using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Other vendors disagree about how a finger is described, and each disagreement used to be a bug report:
/// "no pointer at all" or "the pointer jumps". These encode the three quirks seen in the wild as rules, so a
/// future change that reintroduces one of them fails here instead of on someone's laptop.
/// </summary>
public class VendorQuirkTests
{
    private static (TouchPoint Point, bool Active) Slot(uint id, ushort x, bool active) =>
        (new TouchPoint(id, x, 0), active);

    [Fact]
    public void SingleFingerReportedWithCountZeroStillProducesOnePoint()
    {
        // Vendor A: ContactCount is only set for multi-touch, so one finger arrives with a declared count of 0.
        var frames = new ContactFrames();
        var frame = frames.Push(0, null, new List<(TouchPoint, bool)>
        {
            Slot(0, 512, active: true)
        });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(1u, frame.ContactCount);
    }

    [Fact]
    public void ContactCountRepeatedInsideEveryCollectionDoesNotDoubleTheFingers()
    {
        // Vendor B: each contact collection repeats the total count, so the first field read is often the
        // untouched link's 0. The frame must follow the active slots, not the header.
        var frames = new ContactFrames();
        var frame = frames.Push(2, null, new List<(TouchPoint, bool)>
        {
            Slot(3, 200, active: true),
            Slot(4, 800, active: true)
        });

        Assert.NotNull(frame);
        Assert.Equal(2, frame!.Points.Count);
        Assert.Equal(2u, frame.ContactCount);
    }

    [Fact]
    public void AScanSplitAcrossTwoReportsKeepsOneLogicalFinger()
    {
        // Vendor C: a hybrid device sends one contact per report for the same scan. The second report must
        // update the same finger instead of creating a ghost.
        var frames = new ContactFrames();
        var first = frames.Push(2, 7001, new List<(TouchPoint, bool)> { Slot(1, 100, active: true) });
        var second = frames.Push(2, 7001, new List<(TouchPoint, bool)>
        {
            Slot(1, 120, active: true),
            Slot(2, 900, active: true)
        });

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(2, second!.Points.Count);
        Assert.DoesNotContain(second.Points, point => point.X == 100 && point.Id == 1);
    }

    [Fact]
    public void AnUnknownHigherSlotIndexIsStillDecoded()
    {
        // Vendor D: slot ids are not 0..n; they start wherever the firmware says. Nothing may assume 0-based ids.
        var frames = new ContactFrames();
        var frame = frames.Push(1, null, new List<(TouchPoint, bool)>
        {
            Slot(9, 42, active: true)
        });

        Assert.NotNull(frame);
        Assert.Single(frame!.Points);
        Assert.Equal(9u, frame.Points[0].Id);
    }
}
