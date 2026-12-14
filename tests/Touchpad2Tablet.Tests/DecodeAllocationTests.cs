using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class DecodeAllocationTests
{
    [Fact]
    public void UnmatchedReportsReuseTheDescriptorPlan()
    {
        using var device = new TouchpadDevice();
        byte[] raw = { 8, 0 };
        for (int i = 0; i < 1000; i++) TouchpadNative.Decode(device, raw);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) TouchpadNative.Decode(device, raw);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(11000, device.NoMatchingSlots);
        Assert.True(allocated < 1024, $"Repeated misses allocated {allocated} bytes");
    }

    [Fact]
    public void EmptyContactAndLiftReportsKeepTheirOwnLists()
    {
        var frames = new ContactFrames();
        var point = new TouchPoint(4, 100, 200);
        var active = frames.Push(1, 2, new() { (point, true) });
        var lift = frames.Push(0, 3, new() { (point, false) });
        Assert.Same(point, Assert.Single(active!.Points));
        Assert.Empty(lift!.Points);
        Assert.NotSame(active.Points, lift.Points);
    }
}
