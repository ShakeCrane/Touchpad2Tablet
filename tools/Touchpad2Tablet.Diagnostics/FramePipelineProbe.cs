using AsusTouchpad;
using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Mapping;
using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Feeds byte-exact Precision Touchpad reports through the *production* decoder
/// (AsusTouchpad.TouchpadNative.Decode) and the *production* output (VMultiPenOutput + AreaMapper),
/// then verifies the result with an independent WM_POINTER receiver.
///
/// The reports are written into a real buffer using the real device's own HID descriptor via
/// HidP_SetUsageValue/HidP_SetUsages, so the byte layout, logical ranges and report id are exactly
/// what Windows would deliver for this touchpad. This closes every software layer between the
/// hardware and the game; only the physical transducer itself still needs a human finger.
/// </summary>
internal static class FramePipelineProbe
{
    private const int HidpInput = 0;
    private const int HidpStatusSuccess = 0x00110000;

    [DllImport("hid.dll")]
    private static extern int HidP_SetUsageValue(
        int reportType, ushort usagePage, ushort linkCollection, ushort usage,
        uint value, IntPtr preparsedData, byte[] report, uint reportLength);

    [DllImport("hid.dll")]
    private static extern int HidP_SetUsages(
        int reportType, ushort usagePage, ushort linkCollection, ushort[] usageList,
        ref uint usageLength, IntPtr preparsedData, byte[] report, uint reportLength);

    public static int Run(string[] args)
    {
        var device = TouchpadNative.Enumerate()
            .OrderByDescending(d => d.InputLength)
            .FirstOrDefault();

        if (device is null)
        {
            Console.WriteLine("no precision touchpad found");
            return 1;
        }

        Console.WriteLine($"device: {device.Name} {device.Vendor:X4}:{device.Product:X4} "
            + $"inputReport={device.InputLength} axes={device.Axes.Count} fields={device.Fields.Count}");
        foreach (var axis in device.Axes.Take(2))
            Console.WriteLine($"  axis usage={axis.Usage:X2} link={axis.Link} report={axis.ReportId} "
                + $"min={axis.Min} max={axis.Max} bits={axis.BitSize}");

        // The contact slot fields the decoder needs, taken from the device itself.
        var slot = device.Axes.First(a => a.Usage == 0x30);
        var reportId = slot.ReportId;
        var contactIdField = device.Fields.FirstOrDefault(f =>
            f.Page == 13 && f.Usage == 0x51 && !f.Button && f.Link == slot.Link);
        var countField = device.Fields.FirstOrDefault(f => f.Page == 13 && f.Usage == 0x54 && !f.Button);
        var hasConfidence = device.Fields.Any(f =>
            f.Page == 13 && f.Usage == 0x47 && f.Button && f.Link == slot.Link);
        Console.WriteLine($"  reportId={reportId} contactIdLink={contactIdField?.Link} "
            + $"countLink={countField?.Link} confidenceDeclared={hasConfidence}");

        if (!VMultiPenOutput.TryOpen(out var output, out var openDetail) || output is null)
        {
            Console.WriteLine("pen output unavailable: " + openDetail);
            return 1;
        }

        var samples = new List<PointerSample>();
        using var sink = new PointerEventSink();
        sink.Sample += sample =>
        {
            lock (samples)
                samples.Add(sample);
        };

        var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
        var left = screenX + (int)(screenWidth * 0.08);
        var top = screenY + (int)(screenHeight * 0.08);
        var width = (int)(screenWidth * 0.84);
        var height = (int)(screenHeight * 0.84);
        sink.Start(left, top, width, height);
        Thread.Sleep(300);

        var failures = 0;
        var mapping = new AreaMapping();
        var cases = new (double Nx, double Ny, string Label)[]
        {
            (0.10, 0.10, "top-left"),
            (0.85, 0.15, "top-right"),
            (0.50, 0.50, "centre"),
            (0.15, 0.85, "bottom-left")
        };

        if (args.Any(a => a.Equals("regions", StringComparison.OrdinalIgnoreCase)))
        {
            // Four configurations a player can actually set up. For each one the expectation is computed here,
            // independently of AreaMapper, from the meaning of the settings: the active area is the given window of
            // the touchpad, inversion mirrors inside it, and rotation turns it about its centre.
            var configurations = new (string Label, AreaMapping Mapping, double Nx, double Ny, double Ex, double Ey)[]
            {
                // corner of the active area, no transform
                ("identity   ", new AreaMapping(), 0.10, 0.10, 0.10, 0.10),
                // a right-hand area: touching its left edge must map to the area's left edge, not the screen's
                ("sub-area   ", new AreaMapping(Left: 0.5, Top: 0, Width: 0.5, Height: 1), 0.75, 0.25, 0.50, 0.25),
                // inverted X: touch at 10% must land at 90%
                ("invert X   ", new AreaMapping(InvertX: true), 0.10, 0.25, 0.90, 0.25),
                // 180 degrees: the top-left corner becomes the bottom-right one
                ("rotate 180 ", new AreaMapping(RotationDegrees: 180), 0.10, 0.10, 0.90, 0.90)
            };

            var regionFailures = 0;
            foreach (var (label, regionMapping, nx, ny, ex, ey) in configurations)
            {
                var decoded = BuildAndDecode(device, nx, ny, reportId, hasConfidence, countField?.Link ?? 0, out var note);
                if (decoded is not { } frame || frame.Points.Count != 1)
                {
                    Console.WriteLine($"  {label} DECODE FAILED ({note})");
                    regionFailures++;
                    continue;
                }

                var (mx, my) = AreaMapper.Map(frame.Points[0].X / 65535d, frame.Points[0].Y / 65535d, regionMapping);
                var ok = Math.Abs(mx - ex) <= 0.01 && Math.Abs(my - ey) <= 0.01;
                if (!ok)
                    regionFailures++;

                Console.WriteLine($"  {label} touch=({nx:F2},{ny:F2}) expected=({ex:F2},{ey:F2}) "
                    + $"mapped=({mx:F2},{my:F2}) " + (ok ? "PASS" : "FAIL"));
            }

            if (regionFailures > 0)
                failures++;
        }

        if (args.Any(a => a.Equals("rate", StringComparison.OrdinalIgnoreCase)))
        {
            // Timed sweep: the production decoder, mapper and pen writer on every frame, so the number below is
            // what one frame costs the application, not what a synthetic benchmark costs.
            const int frames = 2000;
            var timings = new List<double>(frames);
            var rateMapping = new AreaMapping();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var rateFailures = 0;

            for (var i = 0; i < frames; i++)
            {
                var t = i / (double)(frames - 1);
                var nx = 0.1 + 0.8 * t;
                var ny = 0.5 + 0.3 * Math.Sin(t * Math.PI);

                var started = System.Diagnostics.Stopwatch.GetTimestamp();
                var decoded = BuildAndDecode(device, nx, ny, reportId, hasConfidence, countField?.Link ?? 0, out _);
                if (decoded is not { } frame || frame.Points.Count != 1)
                {
                    rateFailures++;
                    continue;
                }

                var (mx, my) = AreaMapper.Map(frame.Points[0].X / 65535d, frame.Points[0].Y / 65535d, rateMapping);
                output.SendPen(mx, my, tipDown: true, pressure: 2048);
                var elapsedUs = (System.Diagnostics.Stopwatch.GetTimestamp() - started)
                    * 1_000_000.0 / System.Diagnostics.Stopwatch.Frequency;
                timings.Add(elapsedUs);
            }

            output.Release();
            clock.Stop();

            timings.Sort();
            var p50 = timings[timings.Count / 2];
            var p95 = timings[(int)(timings.Count * 0.95)];
            var achieved = frames / clock.Elapsed.TotalSeconds;
            var budgetUs = 8000.0; // one 125 Hz report interval
            var headroom = budgetUs / Math.Max(p95, 0.1);

            Console.WriteLine($"  rate sweep : {frames} frames in {clock.Elapsed.TotalSeconds:F2}s "
                + $"= {achieved:F0} frames/s, per frame p50={p50:F1}us p95={p95:F1}us");
            Console.WriteLine($"  headroom   : p95 is {headroom:F0}x inside a 125 Hz (8 ms) report interval");
            if (rateFailures > 0)
            {
                Console.WriteLine($"  rate sweep FAILED on {rateFailures}/{frames} frames");
                failures++;
            }
        }

        try
        {
            foreach (var (nx, ny, label) in cases)
            {
                var decoded = BuildAndDecode(device, nx, ny, reportId, hasConfidence, countField?.Link ?? 0, out var decodeNote);
                if (decoded is not { } frame || frame.Points.Count != 1 || frame.ContactCount != 1)
                {
                    Console.WriteLine($"  {label,-12} DECODE FAILED ({decodeNote})");
                    failures++;
                    continue;
                }

                var point = frame.Points[0];
                var (mx, my) = AreaMapper.Map(point.X / 65535d, point.Y / 65535d, mapping);
                var expectedX = screenX + (int)Math.Round(mx * (screenWidth - 1));
                var expectedY = screenY + (int)Math.Round(my * (screenHeight - 1));

                lock (samples)
                    samples.Clear();

                output.SendPen(mx, my, tipDown: true, pressure: 2048);
                Thread.Sleep(90);

                List<PointerSample> received;
                lock (samples)
                    received = samples.ToList();

                var penDown = received.FirstOrDefault(s =>
                    s.PointerType == PointerInterop.PointerTypePen
                    && (s.Flags & PointerInterop.FlagDown) != 0);

                if (penDown is null)
                {
                    Console.WriteLine($"  {label,-12} raw=({point.X},{point.Y}) expected=({expectedX},{expectedY}) "
                        + $"no PT_PEN message (messages={received.Count}) FAIL");
                    failures++;
                    continue;
                }

                var distance = Math.Sqrt(
                    Math.Pow(penDown.X - expectedX, 2) + Math.Pow(penDown.Y - expectedY, 2));
                var pass = distance <= 6;
                if (!pass)
                    failures++;

                Console.WriteLine($"  {label,-12} decoded=({point.X},{point.Y}) mapped=({mx:F3},{my:F3}) "
                    + $"expected=({expectedX},{expectedY}) pen=({penDown.X},{penDown.Y}) "
                    + $"distance={distance:F1}px " + (pass ? "PASS" : "FAIL"));
                output.Release();
                Thread.Sleep(30);
            }
        }
        finally
        {
            sink.Dispose();
            output.Dispose();
            device.Dispose();
        }

        Console.WriteLine(failures == 0
            ? $"PASS: {cases.Length} synthetic-but-real-descriptor frames decoded and injected at the expected absolute positions."
            : $"FAIL: {failures}/{cases.Length} frames did not round-trip.");
        return failures == 0 ? 0 : 3;
    }

    private static TouchFrame? BuildAndDecode(
        TouchpadDevice device, double nx, double ny, byte reportId, bool hasConfidence,
        ushort countLink, out string note) => TouchpadNative.Decode(device,
            BuildInput(device, nx, ny, reportId, hasConfidence, countLink, out note));

    internal static byte[] BuildInput(
        TouchpadDevice device, double nx, double ny, byte reportId, bool hasConfidence,
        ushort countLink, out string note)
    {
        var slot = device.Axes.First(a => a.Usage == 0x30);
        var yAxis = device.Axes.First(a => a.Usage == 0x31 && a.Link == slot.Link);

        var rawX = (uint)Math.Round(slot.Min + (slot.Max - slot.Min) * nx);
        var rawY = (uint)Math.Round(yAxis.Min + (yAxis.Max - yAxis.Min) * ny);

        var report = new byte[device.InputLength];
        report[0] = reportId;

        var ok = true;
        ok &= Set(device, report, 1, slot.Link, 0x30, rawX);
        ok &= Set(device, report, 1, yAxis.Link, 0x31, rawY);
        ok &= Set(device, report, 13, slot.Link, 0x51, 7);
        ok &= Set(device, report, 13, countLink, 0x54, 1);

        var usages = hasConfidence ? new ushort[] { 0x42, 0x47 } : new[] { (ushort)0x42 };
        var usageCount = (uint)usages.Length;
        if (HidP_SetUsages(HidpInput, 13, slot.Link, usages, ref usageCount, device.Descriptor, report, (uint)report.Length)
            != HidpStatusSuccess)
            ok = false;

        note = ok ? "ok" : "hidp set failed";
        return report;
    }

    private static bool Set(
        TouchpadDevice device, byte[] report, ushort page, ushort link, ushort usage, uint value) =>
        HidP_SetUsageValue(HidpInput, page, link, usage, value, device.Descriptor, report, (uint)report.Length)
        == HidpStatusSuccess;
}
