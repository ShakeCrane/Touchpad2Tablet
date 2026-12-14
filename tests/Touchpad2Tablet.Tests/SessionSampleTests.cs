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
    public void PublishingDoesNotAllocatePerFrame()
    {
        var slot = new SessionSample<Point>();
        var generation = slot.Generation;
        // Isolate the input loop from the test host. Count only sample publication,
        // keeping thread start, timestamps and the first JIT pass outside the measurements.
        var rounds = new long[5];
        var worker = new Thread(() =>
        {
            var timestamp = DateTimeOffset.UtcNow;
            for (int round = -1; round < rounds.Length; round++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 10_000; i++)
                    slot.Publish(generation, new Point(i, i, "tablet", timestamp));
                var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (round >= 0) rounds[round] = bytes;
            }
        }) { IsBackground = true };
        worker.Start();
        Assert.True(worker.Join(TimeSpan.FromSeconds(10)));
        Assert.True(rounds.Count(bytes => bytes == 0) >= 4,
            $"Expected zero steady-state allocations. Bytes per 10,000 frames: {string.Join(", ", rounds)}");
        Assert.Equal(9999, slot.Read()!.Value.X);
    }
}
