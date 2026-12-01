using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Mapping;
using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Hardware-backed check of the output half of the pipeline: area mapping -> pen report -> VMulti
/// control channel -> Windows pen pointer. Positions are verified through an independent
/// WM_POINTER receiver, so a successful WriteFile can never be mistaken for consumed input.
/// A final sample after the receiver is destroyed verifies the legacy cursor promotion that
/// osu!stable relies on.
/// </summary>
internal static class PipelineTestProbe
{
    public static int Run(string[] args)
    {
        if (!VMultiPenOutput.TryOpen(out var output, out var openDetail) || output is null)
        {
            Console.WriteLine("open failed: " + openDetail);
            return 1;
        }

        using (output)
        {
            Console.WriteLine("channel: " + openDetail);
            var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
            Console.WriteLine($"virtual screen {screenWidth}x{screenHeight} at ({screenX},{screenY})");

            var cases = new (double Nx, double Ny, string Label)[]
            {
                (0.10, 0.10, "top-left"),
                (0.90, 0.10, "top-right"),
                (0.50, 0.50, "centre"),
                (0.10, 0.90, "bottom-left"),
                (0.90, 0.90, "bottom-right"),
                (0.10, 0.10, "top-left repeat")
            };

            var samples = new List<PointerSample>();
            var promotedWhileConsuming = 0;
            using var sink = new PointerEventSink();
            sink.Sample += sample =>
            {
                lock (samples)
                    samples.Add(sample);
                if (sample.PointerType == 0 && sample.IsPromotedPointerMessage)
                    Interlocked.Increment(ref promotedWhileConsuming);
            };

            var left = screenX + (int)(screenWidth * 0.05);
            var top = screenY + (int)(screenHeight * 0.05);
            var width = (int)(screenWidth * 0.90);
            var height = (int)(screenHeight * 0.90);
            sink.Start(left, top, width, height);
            Thread.Sleep(300);

            var failures = 0;
            var mapping = new AreaMapping();

            foreach (var (nx, ny, label) in cases)
            {
                var (mx, my) = AreaMapper.Map(nx, ny, mapping);
                var expectedX = screenX + (int)Math.Round(mx * (screenWidth - 1));
                var expectedY = screenY + (int)Math.Round(my * (screenHeight - 1));

                lock (samples)
                    samples.Clear();

                // In range first, then contact: this is the hover -> touch transition Windows expects.
                // Repeat the contact sample the way a real 100 Hz touchpad stream would.
                output.SendPen(mx, my, tipDown: false, pressure: 0);
                Thread.Sleep(12);
                for (var frame = 0; frame < 3; frame++)
                {
                    output.SendPen(mx, my, tipDown: true, pressure: 2000);
                    Thread.Sleep(10);
                }

                Thread.Sleep(60);
                output.Release();
                Thread.Sleep(40);

                List<PointerSample> received;
                lock (samples)
                    received = samples.ToList();

                var penDown = received.FirstOrDefault(s =>
                    s.PointerType == PointerInterop.PointerTypePen
                    && (s.Flags & PointerInterop.FlagDown) != 0);

                if (penDown is null)
                {
                    Console.WriteLine($"  {label,-16} expected=({expectedX},{expectedY}) no PT_PEN DOWN received "
                        + $"(messages={received.Count}) FAIL");
                    failures++;
                    continue;
                }

                var distance = Math.Sqrt(
                    Math.Pow(penDown.X - expectedX, 2) + Math.Pow(penDown.Y - expectedY, 2));
                var pass = distance <= 4;
                if (!pass)
                    failures++;

                Console.WriteLine($"  {label,-16} expected=({expectedX},{expectedY}) pen=({penDown.X},{penDown.Y}) "
                    + $"pressure={(penDown.HasPressure ? penDown.Pressure.ToString() : "n/a")} "
                    + $"distance={distance:F1}px " + (pass ? "PASS" : "FAIL"));
            }

            Console.WriteLine($"  pointer-aware window: legacy mouse messages alongside WM_POINTER = {promotedWhileConsuming}");
            sink.Dispose();
            Thread.Sleep(200);

            // Legacy promotion check: a window that does not consume WM_POINTER must receive
            // promoted mouse input and the system cursor must follow the pen. This is the path
            // osu!stable (RawInput off) depends on.
            var promoteSamples = new List<PointerSample>();
            using var promoteSink = new PointerEventSink { ConsumePointerMessages = false };
            promoteSink.Sample += sample =>
            {
                lock (promoteSamples)
                    promoteSamples.Add(sample);
            };
            promoteSink.Start(left, top, width, height);
            Thread.Sleep(250);

            var promoteX = left + width / 3;
            var promoteY = top + height / 3;
            output.SendPen(
                promoteX / (double)(screenWidth - 1),
                promoteY / (double)(screenHeight - 1), true, 2000);
            Thread.Sleep(140);
            var (actualCursorX, actualCursorY) = PointerProbe.Cursor();
            var cursorDistance = Math.Sqrt(
                Math.Pow(actualCursorX - promoteX, 2) + Math.Pow(actualCursorY - promoteY, 2));
            var cursorPass = cursorDistance <= 4;
            if (!cursorPass)
                failures++;

            int mouseCount;
            lock (promoteSamples)
                mouseCount = promoteSamples.Count(s => s.PointerType == 0 && s.IsPromotedPointerMessage);

            Console.WriteLine($"  legacy cursor   expected=({promoteX},{promoteY}) actual=({actualCursorX},{actualCursorY}) "
                + $"distance={cursorDistance:F1}px promotedMouseMessages={mouseCount} "
                + (cursorPass ? "PASS" : "FAIL"));

            // Hover check: move-only mode never presses the tip, so the cursor must still follow the
            // pen and no promoted button may be produced. This is the path the "move only, click
            // with the keyboard" play style depends on.
            lock (promoteSamples)
                promoteSamples.Clear();
            var hoverX = left + width / 2;
            var hoverY = top + height / 4;
            for (var frame = 0; frame < 3; frame++)
            {
                output.SendPen(
                    hoverX / (double)(screenWidth - 1),
                    hoverY / (double)(screenHeight - 1), false, 0);
                Thread.Sleep(10);
            }

            Thread.Sleep(140);
            var (hoverCursorX, hoverCursorY) = PointerProbe.Cursor();
            var hoverDistance = Math.Sqrt(
                Math.Pow(hoverCursorX - hoverX, 2) + Math.Pow(hoverCursorY - hoverY, 2));
            int hoverButtons;
            lock (promoteSamples)
                hoverButtons = promoteSamples.Count(s =>
                    s.PointerType == 0 && s.IsPromotedPointerMessage && s.Message != "WM_MOUSEMOVE");
            var hoverPass = hoverDistance <= 4 && hoverButtons == 0;
            if (!hoverPass)
                failures++;

            Console.WriteLine($"  hover move-only expected=({hoverX},{hoverY}) actual=({hoverCursorX},{hoverCursorY}) "
                + $"distance={hoverDistance:F1}px promotedButtons={hoverButtons} "
                + (hoverPass ? "PASS" : "FAIL"));

            Console.WriteLine(failures == 0
                ? $"PASS: {cases.Length + 2} checks landed within 4px of the requested absolute position."
                : $"FAIL: {failures} check(s) did not land where requested.");
            return failures == 0 ? 0 : 3;
        }
    }
}
