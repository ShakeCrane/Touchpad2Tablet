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
    public void RetainedContactAndLiftAreIndependentSnapshots()
    {
        var frames = new ContactFrames();
        var point = new TouchPoint(4, 100, 200);
        var active = frames.Push(1, 2, new() { (point, true) });
        var lift = frames.Push(0, 3, new() { (point, false) });
        Assert.Equal(point, Assert.Single(active.Points));
        Assert.Empty(lift.Points);
        var multi = frames.Push(2, 4, new() { (point, true), (new TouchPoint(8, 33, 22), true) });
        var copy = multi.Points.ToList();
        copy.Clear();
        Assert.Equal(2, multi.Points.Count);
        Assert.Equal(8u, multi.Points[1].Id);
        Assert.Equal(point, active.Points[0]);
        Assert.Empty(lift.Points);
    }

    [Fact]
    public async Task SingleContactAndLiftAssemblyDoNotAllocate()
    {
        var frames = new ContactFrames();
        var slots = new List<(TouchPoint, bool)> { (default, false) };
        int count = 0;
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (int i = 0; i < 10_000; i++)
            {
                slots[0] = (new TouchPoint(4, (ushort)i, 200), i % 2 == 0);
                var frame = frames.Push((uint)(1 - i % 2), (uint)i, slots);
                count += frame.Points.Count;
            }
        });
        Assert.Equal(30_000, count);
    }
}
