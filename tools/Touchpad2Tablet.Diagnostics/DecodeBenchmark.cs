using AsusTouchpad;
using System.Diagnostics;

namespace Touchpad2Tablet.Diagnostics;

internal static class DecodeBenchmark
{
    public static int Run()
    {
        var devices = TouchpadNative.Enumerate();
        try
        {
            if (devices.Count == 0) { Console.WriteLine("No Precision Touchpad"); return 2; }
            foreach (var device in devices) Measure(device);
            return 0;
        }
        finally { foreach (var device in devices) device.Dispose(); }
    }

    private static void Measure(TouchpadDevice device)
    {
        const int frames = 32768;
        var slot = device.Axes.First(a => a.Usage == 0x30);
        bool confidence = device.Fields.Any(f => f.Page == 13 && f.Usage == 0x47 && f.Button &&
            f.Link == slot.Link && f.Report == slot.ReportId);
        ushort countLink = device.Fields.First(f => f.Page == 13 && f.Usage == 0x54 && !f.Button &&
            f.Report == slot.ReportId).Link;
        var reports = new byte[256][];
        for (int i = 0; i < reports.Length; i++)
        {
            reports[i] = FramePipelineProbe.BuildInput(device, i / 255d, (i * 13 % 256) / 255d,
                slot.ReportId, confidence, countLink, out var note);
            if (note != "ok") throw new InvalidOperationException(note);
            if (i % 8 == 7) Array.Clear(reports[i], 1, reports[i].Length - 1);
        }
        var ticks = new long[frames];
        for (int i = 0; i < 10000; i++) TouchpadNative.Decode(device, reports[i & 255]);
        ulong hash = 14695981039346656037UL;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < frames; i++)
        {
            var start = Stopwatch.GetTimestamp();
            var decoded = TouchpadNative.Decode(device, reports[i & 255]);
            ticks[i] = Stopwatch.GetTimestamp() - start;
            int expected = i % 8 == 7 ? 0 : 1;
            if (decoded is not { } frame || frame.Points.Count != expected || frame.ContactCount != expected)
                throw new InvalidOperationException($"Invalid frame {i}");
            ulong data = expected == 0 ? 0 : ((ulong)frame.Points[0].Id << 32)
                | ((ulong)frame.Points[0].X << 16) | frame.Points[0].Y;
            hash = unchecked((hash ^ data) * 1099511628211UL);
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Array.Sort(ticks);
        double Time(int percentile) => ticks[frames * percentile / 100] * 1e6 / Stopwatch.Frequency;
        Console.WriteLine($"{device.Connection} bytes={device.InputLength} frames={frames} hash={hash:X16} " +
            $"B/frame={allocated / (double)frames:F1} us p50={Time(50):F2} p95={Time(95):F2} p99={Time(99):F2}");
    }
}
