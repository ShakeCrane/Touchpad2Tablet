using System.Diagnostics;
using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Measures the write path only: how long <c>SendPen</c> takes to hand one 10-byte pen report to the
/// VMulti control channel. The other half of the end-to-end number (capture timestamp to this call)
/// needs a real finger on the touchpad, so it is reported separately by the running app's log when a
/// human is present.
/// </summary>
internal static class VMultiLatencyProbe
{
    public static int Run(string[] args)
    {
        var samples = 500;
        if (args.Length > 0 && int.TryParse(args[0], out var parsed) && parsed > 0)
            samples = parsed;

        if (!VMultiPenOutput.TryOpen(out var output, out var detail) || output is null)
        {
            Console.WriteLine("pen output unavailable: " + detail);
            return 1;
        }

        using (output)
        {
            Console.WriteLine($"writing {samples} reports at the centre of the virtual screen");

            // Warm up so the first-call cost (channel open, buffer allocation) is not in the numbers.
            for (var i = 0; i < 20; i++)
                output.SendPen(0.5, 0.5, tipDown: false, pressure: 0);

            var timings = new long[samples];
            var watch = new Stopwatch();
            for (var i = 0; i < samples; i++)
            {
                // Wobble a couple of units so the report is never identical to the previous one: some
                // stacks coalesce identical reports and would understate the cost.
                var x = 0.5 + (i % 2 == 0 ? 0.0005 : -0.0005);
                watch.Restart();
                output.SendPen(x, 0.5, tipDown: false, pressure: 0);
                watch.Stop();
                timings[i] = watch.ElapsedTicks;
            }

            output.Release();

            Array.Sort(timings);
            var us = timings.Select(t => t * 1_000_000d / Stopwatch.Frequency).ToArray();
            var p50 = Percentile(us, 0.50);
            var p95 = Percentile(us, 0.95);
            Console.WriteLine($"write latency (us): min={us[0]:F1} p50={p50:F1} p95={p95:F1} max={us[^1]:F1}");

            // A report every 4 ms is 250 Hz, far above any touchpad report rate: the point is to show the
            // write path itself is not the bottleneck.
            var passed = p95 < 2000;
            Console.WriteLine(passed
                ? "PASS: the VMulti write path stays far below a frame budget (p95 < 2 ms)."
                : "FAIL: the write path is slow enough to matter (p95 >= 2 ms).");
            return passed ? 0 : 3;
        }
    }

    private static double Percentile(double[] sortedValues, double fraction)
    {
        if (sortedValues.Length == 0)
            return 0;

        var index = (int)Math.Round((sortedValues.Length - 1) * fraction);
        return sortedValues[Math.Clamp(index, 0, sortedValues.Length - 1)];
    }
}
