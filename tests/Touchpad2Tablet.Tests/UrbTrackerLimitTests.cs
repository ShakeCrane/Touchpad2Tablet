using System;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The pending-URB table grows with the client's in-flight requests. A real client keeps one interrupt IN waiting, so
/// the table only grows when something is wrong - which is exactly when it should stop growing.
/// </summary>
public class UrbTrackerLimitTests
{
    private static PendingUrb Urb(uint sequence) =>
        new(SequenceNumber: sequence, DeviceId: 1, Direction: 1, Endpoint: 1, BufferLength: 8, StartFrame: 0);

    [Fact]
    public void NormalSubmissionsAreAccepted()
    {
        var tracker = new UrbTracker();

        Assert.True(tracker.Add(Urb(1)));
        Assert.True(tracker.Add(Urb(2)));
        Assert.Equal(2, tracker.Count);
    }

    [Fact]
    public void TheTableStopsGrowingAtTheCeiling()
    {
        var tracker = new UrbTracker();

        for (var i = 0; i < UrbTracker.MaxPending; i++)
            Assert.True(tracker.Add(Urb((uint)i)));

        Assert.True(tracker.IsFull);
        Assert.False(tracker.Add(Urb(9999)));
        Assert.Equal(UrbTracker.MaxPending, tracker.Count);
    }

    [Fact]
    public void ARepeatedSequenceStillReplaces()
    {
        var tracker = new UrbTracker();
        tracker.Add(Urb(7));

        // an UNLINK/retry path re-uses the sequence number; that must not be refused as "full"
        Assert.True(tracker.Add(Urb(7)));
        Assert.Equal(1, tracker.Count);
    }

    [Fact]
    public void TheCeilingIsFarAboveAnyRealClient()
    {
        // a HID client keeps one interrupt IN in flight; the ceiling exists for misbehaving ones
        Assert.True(UrbTracker.MaxPending >= 16);
        Assert.True(UrbTracker.MaxPending <= 1024);
    }
}
