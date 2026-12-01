using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;
using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Objective game-side check that needs no human eyes: move the virtual pen to two far-apart
/// positions while a target window is foreground, capture the screen before and after, and report
/// where the rendered content actually changed. If the application consumes the pen, the change
/// blob is centred on the requested position each time.
///
/// This deliberately avoids assuming "the cursor moved" proves in-game behaviour: the game draws
/// its own cursor, so the pixels are the evidence.
/// </summary>
internal static class GameScreenProbe
{
    private const int Srccopy = 0x00CC0020;
    private const int Captureblt = 0x40000000;
    private const uint DibRgbColors = 0;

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
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int command);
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

    public static int Run(string[] args)
    {
        var processName = args.FirstOrDefault() ?? "osu!";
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
        ShowWindow(target.MainWindowHandle, 9 /* SW_RESTORE */);
        SetForegroundWindow(target.MainWindowHandle);
        Thread.Sleep(1200);

        var foreground = GetForegroundWindow();
        Console.WriteLine($"foreground now 0x{foreground:X} (target 0x{target.MainWindowHandle:X}) "
            + $"isTarget={foreground == target.MainWindowHandle}");

        if (!VMultiPenOutput.TryOpen(out var output, out var detail) || output is null)
        {
            Console.WriteLine("pen output unavailable: " + detail);
            return 1;
        }

        using (output)
        {
            GetClientRect(target.MainWindowHandle, out var client);
            var origin = default(Point);
            ClientToScreen(target.MainWindowHandle, ref origin);
            var width = Math.Min(client.Right, 1920);
            var height = Math.Min(client.Bottom, 1080);
            Console.WriteLine($"client origin=({origin.X},{origin.Y}) size={width}x{height}");

            var positions = new[]
            {
                (Fraction: 0.30, Label: "A"),
                (Fraction: 0.70, Label: "B")
            };

            byte[]? previous = null;
            (int X, int Y) previousTarget = (0, 0);
            var failures = 0;

            foreach (var (fraction, label) in positions)
            {
                var x = origin.X + (int)(width * fraction);
                var y = origin.Y + (int)(height * 0.5);

                // Clear the pen and park the OS cursor far away first, so the diff cannot be
                // explained by the system cursor alone.
                output.Release();
                SetCursorPos(origin.X + width - 4, origin.Y + 4);
                Thread.Sleep(120);

                var before = Capture(origin.X, origin.Y, width, height);
                if (before is null)
                {
                    Console.WriteLine("screen capture failed");
                    return 1;
                }

                output.SendPen(x / 32767d, y / 32767d, tipDown: true, pressure: 2048);
                Thread.Sleep(450);
                var after = Capture(origin.X, origin.Y, width, height);
                output.Release();
                if (after is null)
                    return 1;

                var (localChanged, controlChanged) = DiffRegion(before, after, width, height,
                    x - origin.X, y - origin.Y, (int)(width * 0.35), (int)(height * 0.5));
                var pass = localChanged > 80 && localChanged > controlChanged * 1.5;
                if (!pass)
                    failures++;

                Console.WriteLine($"  position {label} ({fraction:P0}) requested=({x},{y}) "
                    + $"localChanged={localChanged} controlChanged={controlChanged} "
                    + (pass ? "PASS" : "FAIL"));

                previous = after;
                previousTarget = (x, y);
            }

            _ = previous;
            _ = previousTarget;
            Console.WriteLine(failures == 0
                ? "PASS: the game's rendered content changed at both requested pen positions."
                : $"FAIL: {failures} position(s) showed no centred change.");
            return failures == 0 ? 0 : 3;
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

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

    private static (int Local, int Control) DiffRegion(
        byte[] before, byte[] after, int width, int height,
        int centerX, int centerY, int controlX, int controlY)
    {
        const int half = 45;
        return (Count(before, after, width, height, centerX, centerY, half),
                Count(before, after, width, height, controlX, controlY, half));

        static int Count(byte[] before, byte[] after, int width, int height, int cx, int cy, int half)
        {
            var changed = 0;
            for (var y = Math.Max(0, cy - half); y < Math.Min(height, cy + half); y++)
            {
                for (var x = Math.Max(0, cx - half); x < Math.Min(width, cx + half); x++)
                {
                    var i = (y * width + x) * 4;
                    var delta = Math.Abs(before[i] - after[i])
                        + Math.Abs(before[i + 1] - after[i + 1])
                        + Math.Abs(before[i + 2] - after[i + 2]);
                    if (delta >= 24)
                        changed++;
                }
            }

            return changed;
        }
    }

    private static (int Changed, int CenterX, int CenterY) Diff(byte[] before, byte[] after, int width, int height)
    {
        long sumX = 0, sumY = 0;
        var changed = 0;
        for (var i = 0; i < before.Length; i += 4)
        {
            var delta = Math.Abs(before[i] - after[i])
                + Math.Abs(before[i + 1] - after[i + 1])
                + Math.Abs(before[i + 2] - after[i + 2]);
            if (delta < 24)
                continue;

            var pixel = i / 4;
            sumX += pixel % width;
            sumY += pixel / width;
            changed++;
        }

        return changed == 0 ? (0, 0, 0) : (changed, (int)(sumX / changed), (int)(sumY / changed));
    }
}
