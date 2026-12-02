using System.Diagnostics;
using System.Text.RegularExpressions;
using HidSharp;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Replays one finger gesture through the real virtual tablet and reads what the host actually receives.
///
/// This exists because the most user-visible tablet bug this project had was the pen jumping when the
/// finger was lifted: the app used to publish (0,0) out-of-range, which made games move the cursor away
/// from where the user left it. Unit tests pin the encoding, but only this probe proves the bytes that
/// leave the device.
/// </summary>
internal static class TabletGestureProbe
{
    private const ushort PressX = 4_000;
    private const ushort PressY = 2_200;
    private const ushort DragX = 8_100;
    private const ushort DragY = 4_900;
    private const ushort Pressure = 512;

    private sealed record Sample(long AtMs, int Length, ushort X, ushort Y, bool InRange, bool Tip, ushort Pressure);

    public static int Run(string[] args)
    {
        var client = FindUsbipClient();
        if (client is null)
        {
            Console.WriteLine("usbip.exe not found; install the signed USB/IP client first");
            return 1;
        }

        var server = new UsbIpServer();
        server.Start();
        var port = 0;
        try
        {
            var attach = RunClient(client, "attach -r 127.0.0.1 -b 1-1 -t");
            var match = Regex.Match(attach, @"\b(\d{1,3})\b");
            if (!match.Success)
            {
                Console.WriteLine("attach failed: " + attach.Trim());
                return 1;
            }

            port = int.Parse(match.Groups[1].Value);
            Console.WriteLine($"attached on port {port}; waiting for the HID device");
            Thread.Sleep(1500);

            var device = DeviceList.Local.GetHidDevices(TabletDescriptors.VendorId, TabletDescriptors.ProductId)
                .OrderByDescending(d => SafeMaxIn(d))
                .FirstOrDefault();
            if (device is null)
            {
                Console.WriteLine("the virtual tablet did not enumerate");
                return 1;
            }

            if (!device.TryOpen(out var stream))
            {
                Console.WriteLine("the virtual tablet could not be opened");
                return 1;
            }

            using (stream)
            {
                var samples = new List<Sample>();
                using var stop = new CancellationTokenSource();
                var reader = new Thread(() => ReadReports(stream, samples, stop.Token)) { IsBackground = true };
                reader.Start();
                Thread.Sleep(200);

                var started = Stopwatch.StartNew();
                Console.WriteLine("gesture: hover -> press -> drag -> lift -> idle");

                Publish(server, PressX, PressY, tipDown: false);
                Thread.Sleep(120);
                Publish(server, PressX, PressY, tipDown: true);
                Thread.Sleep(120);
                Publish(server, DragX, DragY, tipDown: true);
                Thread.Sleep(120);
                Publish(server, DragX, DragY, tipDown: false);   // the lift under test
                Thread.Sleep(400);                                // then silence, exactly like a real idle finger
                stop.Cancel();
                reader.Join(1000);

                Console.WriteLine($"{samples.Count} reports received in {started.ElapsedMilliseconds} ms");
                foreach (var sample in samples)
                    Console.WriteLine($"  t+{sample.AtMs,4}ms len={sample.Length} x={sample.X,5} y={sample.Y,5} "
                        + $"inRange={(sample.InRange ? 1 : 0)} tip={(sample.Tip ? 1 : 0)} pressure={sample.Pressure}");

                return Assert(samples);
            }
        }
        finally
        {
            if (port > 0)
                RunClient(client, $"detach -p {port}");
            server.StopAsync().GetAwaiter().GetResult();
        }
    }

    private static int Assert(List<Sample> samples)
    {
        if (samples.Count == 0)
        {
            Console.WriteLine("FAIL: the host received no reports at all");
            return 1;
        }

        var failures = new List<string>();

        var press = samples.FirstOrDefault(s => s.Tip && s.X == PressX && s.Y == PressY);
        if (press is null)
            failures.Add("no tip-down report at the press position");

        var drag = samples.FirstOrDefault(s => s.Tip && s.X == DragX && s.Y == DragY);
        if (drag is null)
            failures.Add("no tip-down report at the drag position");

        var last = samples[^1];
        if (last.Tip)
            failures.Add("the last report still has the tip down");
        if (!last.InRange)
            failures.Add("the last report left the pen out of range");
        if (last.X != DragX || last.Y != DragY)
            failures.Add($"the pen did not stay where it was lifted (last={last.X},{last.Y} expected={DragX},{DragY})");
        if (last.Pressure != 0)
            failures.Add($"the last report still carries pressure ({last.Pressure})");

        // The jump this probe guards against: a report at the origin would mean "pen teleported home".
        if (samples.Any(s => s.X == 0 && s.Y == 0))
            failures.Add("a report was published at (0,0), which is what made games move the cursor");

        if (failures.Count > 0)
        {
            foreach (var failure in failures)
                Console.WriteLine("FAIL: " + failure);
            return 1;
        }

        Console.WriteLine("PASS: press and drag arrived, and the lift left the pen in range at the drag position");
        return 0;
    }

    private static void Publish(UsbIpServer server, ushort x, ushort y, bool tipDown) =>
        server.State.Publish(x, y, tipDown, tipDown ? Pressure : (ushort)0);

    private static void ReadReports(HidStream stream, List<Sample> samples, CancellationToken token)
    {
        var buffer = new byte[64];
        var clock = Stopwatch.StartNew();
        while (!token.IsCancellationRequested)
        {
            int read;
            try
            {
                read = stream.Read(buffer, 0, buffer.Length);
            }
            catch
            {
                return;
            }

            if (read <= 0)
                continue;

            // The device is declared with report ID 2, so the payload starts after the id byte.
            var offset = read >= 8 && buffer[0] == 2 ? 1 : 0;
            if (read - offset < 7)
                continue;

            var x = (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
            var y = (ushort)(buffer[offset + 2] | (buffer[offset + 3] << 8));
            var flags = buffer[offset + 4];
            var pressure = (ushort)(buffer[offset + 5] | (buffer[offset + 6] << 8));
            lock (samples)
                samples.Add(new Sample(clock.ElapsedMilliseconds, read, x, y,
                    (flags & TabletPenReport.FlagInRange) != 0, (flags & 0x04) != 0, pressure));
        }
    }

    private static int SafeMaxIn(HidDevice device)
    {
        try
        {
            return device.GetMaxInputReportLength();
        }
        catch
        {
            return 0;
        }
    }

    private static string? FindUsbipClient()
    {
        foreach (var candidate in new[]
                 {
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "USBip", "usbip.exe")
                 })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    private static string RunClient(string client, string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(client, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        });

        if (process is null)
            return string.Empty;

        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(8000);
        return output;
    }
}
