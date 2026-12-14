using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class SessionSampleTests
{
    private readonly record struct Point(long X, long Y, string Mode, DateTimeOffset At);

    [Fact]
    public void PreviousReaderCannotOverwriteOrResurrectASample()
    {
        var slot = new SessionSample<Point>();
        var old = slot.Generation;
        var point = new Point(1, 2, "tablet", DateTimeOffset.UtcNow);
        slot.Publish(old, point);
        Assert.Equal(point, slot.Read());
        slot.Reset();
        slot.Publish(old, point);
        Assert.Null(slot.Read());
        var current = point with { X = 3 };
        slot.Publish(slot.Generation, current);
        slot.Publish(old, point);
        Assert.Equal(current, slot.Read());
    }

    [Fact]
    public async Task PublishingDoesNotAllocatePerFrame()
    {
        var slot = new SessionSample<Point>();
        var generation = slot.Generation;
        var timestamp = DateTimeOffset.UtcNow;
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (int i = 0; i < 10_000; i++)
                slot.Publish(generation, new Point(i, i, "tablet", timestamp));
        });
        Assert.Equal(9999, slot.Read()!.Value.X);
    }
}
