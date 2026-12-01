using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Output;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// The same measured-position check as <see cref="GameScreenProbe"/>, but the pen is the virtual
/// HID tablet instead of the VMulti pen: the probe runs the USB/IP server itself, attaches the
/// device through the signed client driver, publishes reports and then measures what the game
/// rendered. This is the only way to prove that a client consumes the OpenTabletDriver report path
/// without a human finger on the touchpad.
/// </summary>
internal static class TabletGameProbe
{
    private const int Srccopy = 0x00CC0020;
    private const int Captureblt = 0x40000000;
    private const uint DibRgbColors = 0;

    /// <summary>Frames combined per position. More frames means less menu-animation noise.</summary>
    private const int MedianFrames = 15;
    private const int MedianIntervalMs = 90;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetWindowDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hDc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(
        IntPtr destDc, int x, int y, int width, int height, IntPtr srcDc, int srcX, int srcY, int rop);
    [DllImport("gdi32.dll")] private static extern int GetDIBits(
        IntPtr hDc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BitmapInfo info, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hDc);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public BitmapInfoHeader Header;
        public uint Colors;
    }

    private sealed record Still(int Width, int Height, byte[] Luma);

    public static int Run(string[] args)
    {
        var processName = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)) ?? "osu!";
        var target = System.Diagnostics.Process.GetProcessesByName(processName)
            .Where(p => p.MainWindowHandle != IntPtr.Zero)
            .OrderByDescending(p => p.MainWindowHandle.ToInt64())
            .FirstOrDefault();

        if (target is null)
        {
            Console.WriteLine($"no window for process '{processName}'");
            return 1;
        }

        Console.WriteLine($"target: {processName} pid={target.Id} hwnd=0x{target.MainWindowHandle:X}");
        SetForegroundWindow(target.MainWindowHandle);
        Thread.Sleep(900);

        if (GetForegroundWindow() != target.MainWindowHandle)
        {
            Console.WriteLine("target is not foreground; focus the game and retry");
            return 1;
        }

        var client = FindUsbipClient();
        if (client is null)
        {
            Console.WriteLine("usbip.exe not found; the signed USB/IP client driver is not installed");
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
            Console.WriteLine($"tablet attached on port {port}; waiting for the device to appear");
            Thread.Sleep(1200);
        {
            GetClientRect(target.MainWindowHandle, out var clientRect);
            var origin = default(Point);
            ClientToScreen(target.MainWindowHandle, ref origin);
            var width = clientRect.Right - clientRect.Left;
            var height = clientRect.Bottom - clientRect.Top;
            Console.WriteLine($"client origin=({origin.X},{origin.Y}) size={width}x{height}");

            var stills = new Dictionary<string, Still>(StringComparer.Ordinal);
            var sequence = new (double Fx, double Fy, string Label)[]
            {
                (0.30, 0.50, "A1"),
                (0.70, 0.50, "B"),
                (0.30, 0.50, "A2"),
                (0.50, 0.88, "C")
            };

            foreach (var (fx, fy, label) in sequence)
            {
                ParkPen(server, origin, width, height, fx, fy);
                var keepAlive = () => SendPenAt(server, origin, width, height, fx, fy);
                var still = CaptureMedian(origin.X, origin.Y, width, height, keepAlive);
                if (still is null)
                {
                    Console.WriteLine("screen capture failed");
                    return 1;
                }

                stills[label] = still;
                Console.WriteLine($"  parked {label} at fraction=({fx:F2},{fy:F2}) "
                    + $"pixel=({origin.X + (int)(width * fx)},{origin.Y + (int)(height * fy)})");
            }

            var failures = 0;
            failures += CheckAppears("A1->B", stills["A1"], stills["B"], 0.70, 0.50);
            failures += CheckAppears("B->C", stills["B"], stills["C"], 0.50, 0.88);
            failures += CheckStable("A1~A2", stills["A1"], stills["A2"], 0.30, 0.50);

            Console.WriteLine(failures == 0
                ? "PASS: the game consumed the virtual tablet reports and rendered the requested absolute positions."
                : $"FAIL: {failures} check(s) failed.");
            return failures == 0 ? 0 : 3;
            }
        }
        finally
        {
            try { server.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false); } catch { }
            if (port != 0)
            {
                try { RunClient(client, $"detach -p {port}"); } catch { }
            }

            try { server.StopAsync().GetAwaiter().GetResult(); } catch { }
            try { server.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
        }
    }

    private static string? FindUsbipClient()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "USBip", "usbip.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "USBip", "usbip.exe")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    private static string RunClient(string client, string arguments)
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo(client, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.Start();
        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(20000);
        return output;
    }

    private static void ParkPen(
        UsbIpServer server, Point origin, int width, int height, double fractionX, double fractionY)
    {
        SendPenAt(server, origin, width, height, fractionX, fractionY);
        Thread.Sleep(160);
    }

    /// <summary>
    /// Sends one hover report at the given fraction. osu! fades its drawn cursor after a moment
    /// without mouse movement, so the capture loop keeps repeating this to hold the cursor visible.
    /// </summary>
    private static int _jitterToggle;

    private static void SendPenAt(
        UsbIpServer server, Point origin, int width, int height, double fractionX, double fractionY)
    {
        // A two-pixel wobble still reads as "the pen is here" but keeps generating mouse movement,
        // which is what keeps the game's own cursor drawn.
        var jitter = (Interlocked.Increment(ref _jitterToggle) & 1) == 0 ? 0 : 48;
        var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
        var penX = origin.X + (int)Math.Round(width * fractionX) + jitter;
        var penY = origin.Y + (int)Math.Round(height * fractionY);
        var nx = Math.Clamp((penX - screenX) / (double)Math.Max(1, screenWidth - 1), 0d, 1d);
        var ny = Math.Clamp((penY - screenY) / (double)Math.Max(1, screenHeight - 1), 0d, 1d);
        server.State.Publish(
            (ushort)Math.Round(nx * TabletPenReport.MaxX),
            (ushort)Math.Round(ny * TabletPenReport.MaxY),
            tipDown: false,
            pressure: 0);
    }

    /// <summary>Cursor must appear in the box at the requested position and be absent from controls.</summary>
    private static int CheckAppears(string label, Still before, Still after, double fx, double fy)
    {
        var (total, centroidX, centroidY) = Diff(before, after, threshold: 40);
        var box = Math.Max(48, (int)(after.Width * 0.05));
        var atTarget = Count(before, after, threshold: 40, (int)(fx * after.Width), (int)(fy * after.Height), box);
        var control = Math.Max(
            Count(before, after, threshold: 40, (int)(after.Width * 0.08), (int)(after.Height * 0.92), box),
            Count(before, after, threshold: 40, (int)(after.Width * 0.92), (int)(after.Height * 0.08), box));
        var pass = atTarget >= 100 && atTarget >= control * 2;
        Console.WriteLine($"  {label,-8} changed={total} centroid=({centroidX},{centroidY}) "
            + $"atTarget({fx:F2},{fy:F2})={atTarget} control={control} " + (pass ? "PASS" : "FAIL"));
        return pass ? 0 : 1;
    }

    /// <summary>Same coordinate twice: no blob may appear anywhere, the cursor did not drift.</summary>
    private static int CheckStable(string label, Still first, Still second, double fx, double fy)
    {
        var (total, centroidX, centroidY) = Diff(first, second, threshold: 40);
        var box = Math.Max(48, (int)(second.Width * 0.05));
        var atTarget = Count(first, second, threshold: 40, (int)(fx * second.Width), (int)(fy * second.Height), box);
        var control = Math.Max(
            Count(first, second, threshold: 40, (int)(second.Width * 0.08), (int)(second.Height * 0.92), box),
            Count(first, second, threshold: 40, (int)(second.Width * 0.92), (int)(second.Height * 0.08), box));
        var pass = atTarget <= Math.Max(80, control * 2);
        Console.WriteLine($"  {label,-8} changed={total} centroid=({centroidX},{centroidY}) "
            + $"atTarget({fx:F2},{fy:F2})={atTarget} control={control} " + (pass ? "PASS" : "FAIL"));
        return pass ? 0 : 1;
    }

    private static (int Count, int CenterX, int CenterY) Diff(Still a, Still b, int threshold)
    {
        if (a.Width != b.Width || a.Height != b.Height)
            return (0, 0, 0);

        long sumX = 0, sumY = 0;
        var changed = 0;
        for (var i = 0; i < a.Luma.Length; i++)
        {
            if (Math.Abs(a.Luma[i] - b.Luma[i]) < threshold)
                continue;
            sumX += i % a.Width;
            sumY += i / a.Width;
            changed++;
        }

        return changed == 0 ? (0, 0, 0) : (changed, (int)(sumX / changed), (int)(sumY / changed));
    }

    private static int Count(Still a, Still b, int threshold, int centerX, int centerY, int box)
    {
        if (a.Width != b.Width || a.Height != b.Height)
            return int.MaxValue;

        var changed = 0;
        for (var y = Math.Max(0, centerY - box); y < Math.Min(a.Height, centerY + box); y++)
        {
            for (var x = Math.Max(0, centerX - box); x < Math.Min(a.Width, centerX + box); x++)
            {
                var i = (y * a.Width) + x;
                if (Math.Abs(a.Luma[i] - b.Luma[i]) >= threshold)
                    changed++;
            }
        }

        return changed;
    }

    /// <summary>Captures several frames and keeps the per-pixel median, which removes UI animation.</summary>
    private static Still? CaptureMedian(int x, int y, int width, int height, Action? keepAlive = null)
    {
        var frames = new List<byte[]>(MedianFrames);
        for (var i = 0; i < MedianFrames; i++)
        {
            keepAlive?.Invoke();
            var frame = Capture(x, y, width, height);
            if (frame is null)
                return null;
            frames.Add(frame);
            Thread.Sleep(MedianIntervalMs);
        }

        var pixels = width * height;
        var luma = new byte[pixels];
        var samples = new byte[frames.Count];
        for (var i = 0; i < pixels; i++)
        {
            for (var f = 0; f < frames.Count; f++)
            {
                var source = i * 4;
                samples[f] = (byte)((frames[f][source] * 114 + frames[f][source + 1] * 587 + frames[f][source + 2] * 299) / 1000);
            }

            Array.Sort(samples);
            luma[i] = samples[samples.Length / 2];
        }

        if (Environment.GetEnvironmentVariable("T2T_SAVE_STILLS") == "1")
        {
            var path = Path.Combine(AppContext.BaseDirectory, $"still-{DateTime.UtcNow:HHmmssfff}.bmp");
            SaveLuma(path, width, height, luma);
            Console.WriteLine("  still saved: " + path);
        }

        return new Still(width, height, luma);
    }

    /// <summary>
    /// Writes the median still as a plain 24-bit BMP. Deliberately dependency free: the diagnostic
    /// tool ships without System.Drawing so it stays a single small binary.
    /// </summary>
    private static void SaveLuma(string path, int width, int height, byte[] luma)
    {
        var rowSize = ((width * 3) + 3) & ~3;
        var imageSize = rowSize * height;
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream);

        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(14 + 40 + imageSize);
        writer.Write(0);
        writer.Write(14 + 40);

        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(imageSize);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[rowSize];
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = 0; x < width; x++)
            {
                var v = luma[(y * width) + x];
                row[x * 3] = v;
                row[(x * 3) + 1] = v;
                row[(x * 3) + 2] = v;
            }

            writer.Write(row);
        }
    }

    private static byte[]? Capture(int x, int y, int width, int height)
    {
        var screenDc = GetWindowDC(GetDesktopWindow());
        if (screenDc == IntPtr.Zero)
            return null;

        var memoryDc = CreateCompatibleDC(screenDc);
        var bitmap = CreateCompatibleBitmap(screenDc, width, height);
        var old = SelectObject(memoryDc, bitmap);
        var ok = BitBlt(memoryDc, 0, 0, width, height, screenDc, x, y, Srccopy | Captureblt);

        byte[]? pixels = null;
        if (ok)
        {
            var info = new BitmapInfo
            {
                Header = new BitmapInfoHeader
                {
                    Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                    Width = width,
                    Height = -height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = DibRgbColors
                }
            };
            pixels = new byte[width * height * 4];
            _ = GetDIBits(memoryDc, bitmap, 0, (uint)height, pixels, ref info, 0);
        }

        SelectObject(memoryDc, old);
        DeleteObject(bitmap);
        DeleteDC(memoryDc);
        ReleaseDC(GetDesktopWindow(), screenDc);
        return pixels;
    }
}
