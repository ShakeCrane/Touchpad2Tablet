using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Writes real VMulti pen reports and reports the observable result from three independent
/// consumers: the system cursor, a WM_POINTER receiver window, and the write return codes.
/// </summary>
internal static class VMultiPenProbe
{
    public static int Run(string[] args)
    {
        var target = double.Parse(Value(args, "--x") ?? "0.30");
        var targetY = double.Parse(Value(args, "--y") ?? "0.60");
        var reportId = byte.Parse(Value(args, "--report-id") ?? "5");
        var repeats = int.Parse(Value(args, "--repeat") ?? "12");
        var useSink = args.Contains("--sink", StringComparer.OrdinalIgnoreCase);

        var maxCoordinate = reportId == VMultiProtocol.DigitizerReportId14Bit
            ? VMultiProtocol.MaxCoordinate14Bit
            : VMultiProtocol.MaxCoordinate16Bit;

        var samples = new List<PointerSample>();
        PointerEventSink? sink = null;
        if (useSink)
        {
            sink = new PointerEventSink();
            sink.Sample += sample =>
            {
                lock (samples)
                    samples.Add(sample);
            };
            sink.Start(100, 100, 900, 600);
            Thread.Sleep(250);
        }

        try
        {
            var (all, _) = HidDeviceEnumerator.EnumerateDetailed();
            var channels = all
                .Where(d => d.UsagePage == HidUsagePages.VendorDefined
                            && d.OutputReportByteLength == VMultiProtocol.ControlReportLength)
                .ToArray();

            Console.WriteLine($"VMulti control channels: {channels.Length}");
            var (screenWidth, screenHeight, originX, originY) = PointerProbe.VirtualScreen();
            var expectedX = originX + target * screenWidth;
            var expectedY = originY + targetY * screenHeight;

            foreach (var channel in channels)
            {
                var group = all.Where(d => d.DeviceGroupKey == channel.DeviceGroupKey).ToArray();
                var digitizers = group.Count(d => d.UsagePage == HidUsagePages.Digitizer);
                Console.WriteLine();
                Console.WriteLine($"{channel.DeviceGroupKey} control {channel.UsagePage:X2}/{channel.Usage:X2} "
                    + $"out={channel.OutputReportByteLength} digitizers={digitizers}");

                using var connection = HidDeviceConnection.TryOpen(channel.DevicePath, writable: true);
                if (connection is null)
                {
                    Console.WriteLine("  open for write: DENIED");
                    continue;
                }

                var xs = (ushort)Math.Round(target * maxCoordinate);
                var ys = (ushort)Math.Round(targetY * maxCoordinate);
                var before = PointerProbe.Cursor();

                // Keep the pen in range and down for several frames so every pending read gets one
                // of our reports, regardless of which collection hidclass queued first.
                var okCount = 0;
                for (var i = 0; i < repeats; i++)
                {
                    var move = VMultiProtocol.BuildPenReport(
                        (ushort)Math.Min(maxCoordinate, xs + i * 40), ys, true, 2000, 0, 0, reportId);
                    if (connection.TryWriteReport(move, out _, out _))
                        okCount++;
                    Thread.Sleep(5);
                }

                Thread.Sleep(120);
                var after = PointerProbe.Cursor();
                Console.WriteLine($"  writes ok={okCount}/{repeats} cursor {before.X},{before.Y} -> "
                    + $"{after.X},{after.Y} expected≈({expectedX:F0},{expectedY:F0}) "
                    + $"moved={(after.X != before.X || after.Y != before.Y)}");

                var releaseOk = connection.TryWriteReport(
                    VMultiProtocol.BuildPenReleaseReport(xs, ys, reportId), out _, out _);
                Console.WriteLine($"  release ok={releaseOk}");
            }
        }
        finally
        {
            sink?.Dispose();
        }

        if (useSink)
        {
            lock (samples)
            {
                var pen = samples.Count(s => s.PointerType == PointerInterop.PointerTypePen);
                var mouse = samples.Count(s => s.PointerType == 0);
                Console.WriteLine($"sink: total={samples.Count} pen={pen} mouse={mouse}");
                foreach (var sample in samples.Take(20))
                    Console.WriteLine("  " + sample);
            }
        }

        return 0;
    }

    private static string? Value(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }

        return null;
    }
}
