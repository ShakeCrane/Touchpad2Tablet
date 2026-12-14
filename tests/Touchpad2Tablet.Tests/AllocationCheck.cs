using Xunit;

namespace Touchpad2Tablet.Tests;

internal static class AllocationCheck
{
    public static async Task AssertSteadyStateAsync(Action batch)
    {
        // Isolate the input loop from the test host. Count only the operation under test,
        // keeping thread start, timestamps and the first JIT pass outside the measurements.
        var rounds = new long[5];
        var operation = new Task(() =>
        {
            for (int round = -1; round < rounds.Length; round++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                batch();
                var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (round >= 0) rounds[round] = bytes;
            }
        }, TaskCreationOptions.LongRunning);
        operation.Start(TaskScheduler.Default);
        await operation.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(rounds.Count(bytes => bytes == 0) >= 4,
            $"Expected zero steady-state allocations. Bytes per 10,000 frames: {string.Join(", ", rounds)}");
    }
}
