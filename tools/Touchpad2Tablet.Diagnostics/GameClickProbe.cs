using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Output;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Proves that a game consumes the virtual pen by making the game *do* something: the pen is moved
/// to a fraction of the client area, the tip is pressed and released, and the rendered frame is
/// compared before and after. A whole-screen transition (menu change) is unambiguous where a subtle
/// cursor sprite is not, and it exercises the exact path a legacy client uses: promoted absolute
/// mouse movement plus promoted left button.
/// </summary>
internal static class GameClickProbe
{
    private const int Srccopy = 0x00CC0020;
    private const int Captureblt = 0x40000000;
    private const uint DibRgbColors = 0;

    public static int Run(string[] args)
    {
        var processName = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal)) ?? "osu!";
        var fractionX = 0.026;
        var fractionY = 0.024;
        if (args.Length > 2 && double.TryParse(args[1], out var fx) && double.TryParse(args[2], out var fy))
        {
            fractionX = fx;
            fractionY = fy;
        }

        var target = System.Diagnostics.Process.GetProcessesByName(processName)
            .Where(p => p.MainWindowHandle != IntPtr.Zero)
            .OrderByDescending(p => p.MainWindowHandle.ToInt64())
            .FirstOrDefault();

        if (target is null)
        {
            Console.WriteLine($"no window for process '{processName}'");
            return 1;
        }

        var useTablet = args.Contains("--tablet", StringComparer.OrdinalIgnoreCase);
        var hoverOnly = args.Contains("--hover", StringComparer.OrdinalIgnoreCase);
        var holdIndex = Array.FindIndex(args, a => a.Equals("--hold", StringComparison.OrdinalIgnoreCase));
        var holdSeconds = 0;
        if (holdIndex >= 0 && holdIndex + 1 < args.Length && int.TryParse(args[holdIndex + 1], out var parsedHold))
            holdSeconds = Math.Clamp(parsedHold, 0, 120);
        VMultiPenOutput? vmulti = null;
        UsbIpServer? server = null;
        string? usbip = null;
        var attachedPort = 0;

        if (useTablet)
        {
            usbip = FindUsbipClient();
            if (usbip is null)
            {
                Console.WriteLine("usbip.exe not found; install the signed USB/IP client driver first");
                return 1;
            }

            server = new UsbIpServer();
            server.Start();
            var attach = RunClient(usbip, "attach -r 127.0.0.1 -b 1-1 -t");
            if (!TryParsePort(attach, out attachedPort))
            {
                Console.WriteLine("attach failed: " + attach.Trim());
                server.StopAsync().GetAwaiter().GetResult();
                return 1;
            }

            Console.WriteLine($"tablet attached on port {attachedPort}; waiting for the HID collection");
            Thread.Sleep(1500);
        }
        else if (!VMultiPenOutput.TryOpen(out vmulti, out var detail) || vmulti is null)
        {
            Console.WriteLine("pen output unavailable: " + detail);
            return 1;
        }

        try
        {
            GetClientRect(target.MainWindowHandle, out var client);
            var origin = default(Point);
            ClientToScreen(target.MainWindowHandle, ref origin);
            var width = client.Right - client.Left;
            var height = client.Bottom - client.Top;

            SetForegroundWindow(target.MainWindowHandle);
            Thread.Sleep(700);
            if (GetForegroundWindow() != target.MainWindowHandle)
            {
                Console.WriteLine("target is not foreground; focus the game and retry");
                return 1;
            }

            Console.WriteLine($"target: {processName} pid={target.Id} client=({origin.X},{origin.Y}) {width}x{height}");

            var before = Capture(origin.X, origin.Y, width, height);
            if (before is null)
            {
                Console.WriteLine("capture failed");
                return 1;
            }

            var penX = origin.X + (int)Math.Round(width * fractionX);
            var penY = origin.Y + (int)Math.Round(height * fractionY);
            Console.WriteLine($"clicking at fraction=({fractionX:F3},{fractionY:F3}) pixel=({penX},{penY})");

            var (screenX, screenY, screenWidth, screenHeight) = PointerInterop.VirtualScreen();
            double nx(double x) => Math.Clamp((x - screenX) / (double)Math.Max(1, screenWidth - 1), 0d, 1d);
            double ny(double y) => Math.Clamp((y - screenY) / (double)Math.Max(1, screenHeight - 1), 0d, 1d);

            // Hover first so the game has the cursor there, then a short, real click.
            void Send(bool tipDown)
            {
                if (server is not null)
                {
                    server.State.Publish(
                        (ushort)Math.Round(nx(penX) * TabletPenReport.MaxX),
                        (ushort)Math.Round(ny(penY) * TabletPenReport.MaxY),
                        tipDown,
                        tipDown ? (ushort)2048 : (ushort)0);
                }
                else
                {
                    vmulti!.SendPen(nx(penX), ny(penY), tipDown, tipDown ? (ushort)2048 : (ushort)0);
                }
            }

            for (var frame = 0; frame < 3; frame++)
            {
                Send(tipDown: false);
                Thread.Sleep(12);
            }

            Thread.Sleep(120);

            if (hoverOnly)
            {
                // Hover only: keep the pen parked so another process can screenshot what the game does
                // with that position (highlight, cursor, tooltip) without any click.
                Console.WriteLine($"hovering; holding for {holdSeconds}s");
                var deadline = DateTime.UtcNow.AddSeconds(holdSeconds);
                while (DateTime.UtcNow < deadline)
                {
                    Send(tipDown: false);
                    Thread.Sleep(60);
                }

                Console.WriteLine("hover finished");
                return 0;
            }

            for (var frame = 0; frame < 3; frame++)
            {
                Send(tipDown: true);
                Thread.Sleep(14);
            }

            if (server is not null)
                server.State.Publish(0, 0, tipDown: false, pressure: 0, inRange: false);
            else
                vmulti!.Release();
            Thread.Sleep(1600);

            var after = Capture(origin.X, origin.Y, width, height);
            if (after is null)
            {
                Console.WriteLine("capture failed");
                return 1;
            }

            SaveIfRequested("before", before, width, height);
            SaveIfRequested("after", after, width, height);

            var changed = 0;
            for (var i = 0; i < before.Length; i += 4)
            {
                var delta = Math.Abs(before[i] - after[i])
                    + Math.Abs(before[i + 1] - after[i + 1])
                    + Math.Abs(before[i + 2] - after[i + 2]);
                if (delta >= 60)
                    changed++;
            }

            var percent = changed * 100d / (width * height);
            Console.WriteLine($"changed pixels: {changed} ({percent:F1}% of the client area)");
            var pass = percent >= 5d;
            Console.WriteLine(pass
                ? "PASS: a pen click at that position changed the game's screen (the game reacted to the pen)."
                : "FAIL: the screen barely changed, so the game did not react at that position.");
            return pass ? 0 : 3;
        }
        finally
        {
            vmulti?.Dispose();
            if (server is not null)
            {
                if (usbip is { } client && attachedPort != 0)
                    RunClient(client, $"detach -p {attachedPort}");
                try { server.StopAsync().GetAwaiter().GetResult(); } catch { }
                try { server.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
            }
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
        using var process = new System.Diagnostics.Process
        {
            StartInfo = new System.Diagnostics.ProcessStartInfo(client, arguments)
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

    private static bool TryParsePort(string output, out int port)
    {
        foreach (var line in output.Split('\n').Reverse())
        {
            var trimmed = line.Trim();
            if (trimmed.Length is > 0 and <= 3 && trimmed.All(char.IsAsciiDigit)
                && int.TryParse(trimmed, out port) && port > 0)
                return true;
        }

        port = 0;
        return false;
    }

    private static void SaveIfRequested(string label, byte[] bgra, int width, int height)
    {
        if (Environment.GetEnvironmentVariable("T2T_SAVE_STILLS") != "1")
            return;

        var path = Path.Combine(AppContext.BaseDirectory, $"click-{label}-{DateTime.UtcNow:HHmmss}.bmp");
        var rowSize = ((width * 3) + 3) & ~3;
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(stream);
        writer.Write((byte)'B');
        writer.Write((byte)'M');
        writer.Write(14 + 40 + (rowSize * height));
        writer.Write(0);
        writer.Write(14 + 40);
        writer.Write(40);
        writer.Write(width);
        writer.Write(height);
        writer.Write((short)1);
        writer.Write((short)24);
        writer.Write(0);
        writer.Write(rowSize * height);
        writer.Write(2835);
        writer.Write(2835);
        writer.Write(0);
        writer.Write(0);

        var row = new byte[rowSize];
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = 0; x < width; x++)
            {
                var i = ((y * width) + x) * 4;
                row[x * 3] = bgra[i];
                row[(x * 3) + 1] = bgra[i + 1];
                row[(x * 3) + 2] = bgra[i + 2];
            }

            writer.Write(row);
        }

        Console.WriteLine("  saved " + path);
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

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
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
    [DllImport("gdi32.dll")]
    private static extern bool BitBlt(
        IntPtr destDc, int x, int y, int width, int height, IntPtr srcDc, int srcX, int srcY, int rop);
    [DllImport("gdi32.dll")]
    private static extern int GetDIBits(
        IntPtr hDc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BitmapInfo info, uint usage);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hDc);
}
