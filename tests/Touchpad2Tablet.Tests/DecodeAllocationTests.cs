using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class DecodeAllocationTests
{
    [Fact]
    public async Task UnmatchedReportsReuseTheDescriptorPlan()
    {
        using var device = new TouchpadDevice();
        byte[] raw = { 8, 0 };
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (int i = 0; i < 10_000; i++) TouchpadNative.Decode(device, raw);
        });
        Assert.Equal(60_000, device.NoMatchingSlots);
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
