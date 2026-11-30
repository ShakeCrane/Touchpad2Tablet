using System.ComponentModel;
using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Runtime matrix for pen/touch injection: separates "the API is broken" from "our call is wrong"
/// by varying the thread, the window foreground state and the pointer type.
/// </summary>
internal static class PenMatrixProbe
{
    public static int Run(string[] args)
    {
        var results = new List<string>();

        // Variant A: pen device created on the same thread that owns the receiving window.
        results.Add(RunVariant("A: pen created on the sink thread", (samples, hwnd, left, top, width, height) =>
        {
            using var pen = SyntheticPenDevice.TryCreate(out var error);
            if (pen is null)
                return "create failed: " + error;

            var x = left + width / 2;
            var y = top + height / 2;
            pen.Inject(x, y, SyntheticPenDevice.State.Down, 700, out _);
            for (var i = 1; i <= 4; i++)
                pen.Inject(x + i * 12, y + i * 8, SyntheticPenDevice.State.Move, 700, out _);
            pen.Inject(x + 48, y + 32, SyntheticPenDevice.State.Up, 0, out _);
            return null;
        }, injectOnSinkThread: true));

        // Variant B: pen created on this thread, sink window forced to the foreground first.
        results.Add(RunVariant("B: pen from main thread, sink foreground", (samples, hwnd, left, top, width, height) =>
        {
            SetForegroundWindow(hwnd);
            using var pen = SyntheticPenDevice.TryCreate(out var error);
            if (pen is null)
                return "create failed: " + error;

            var x = left + width / 2;
            var y = top + height / 2;
            pen.Inject(x, y, SyntheticPenDevice.State.Down, 700, out _);
            pen.Inject(x + 20, y + 20, SyntheticPenDevice.State.Move, 700, out _);
            pen.Inject(x + 40, y + 40, SyntheticPenDevice.State.Up, 0, out _);
            return null;
        }, injectOnSinkThread: false));

        // Variant C: classic touch injection, to prove whether any synthetic pointer type lands.
        results.Add(RunVariant("C: touch injection", (samples, hwnd, left, top, width, height) =>
        {
            if (!InitializeTouchInjection(4, 1))
                return "InitializeTouchInjection failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message;

            var x = left + width / 2;
            var y = top + height / 2;
            InjectTouch(x, y, PointerInterop.FlagInRange | PointerInterop.FlagInContact
                              | PointerInterop.FlagDown | PointerInterop.FlagPrimary);
            Thread.Sleep(20);
            InjectTouch(x + 25, y + 15, PointerInterop.FlagInRange | PointerInterop.FlagInContact
                              | PointerInterop.FlagUpdate | PointerInterop.FlagPrimary);
            Thread.Sleep(20);
            InjectTouch(x + 50, y + 30, PointerInterop.FlagUp);
            return null;
        }, injectOnSinkThread: false));

        foreach (var result in results)
            Console.WriteLine(result);

        return 0;
    }

    private static string RunVariant(
        string name, Func<List<PointerSample>, IntPtr, int, int, int, int, string?> inject,
        bool injectOnSinkThread)
    {
        const int left = 240, top = 220, width = 420, height = 300;
        var samples = new List<PointerSample>();
        using var sink = new PointerEventSink();
        sink.Sample += sample =>
        {
            lock (samples)
                samples.Add(sample);
        };

        string? failure = null;
        IntPtr hwnd = IntPtr.Zero;
        if (injectOnSinkThread)
        {
            sink.Start(left, top, width, height, window =>
            {
                hwnd = window;
                failure = inject(samples, window, left, top, width, height);
            });
        }
        else
        {
            sink.Start(left, top, width, height);
            hwnd = IntPtr.Zero;
            Thread.Sleep(150);
            failure = inject(samples, IntPtr.Zero, left, top, width, height);
        }

        Thread.Sleep(400);
        lock (samples)
        {
            var penCount = samples.Count(s => s.PointerType == PointerInterop.PointerTypePen);
            var touchCount = samples.Count(s => s.PointerType == PointerInterop.PointerTypeTouch);
            var mouseCount = samples.Count(s => s.PointerType == 0);
            var detail = string.Join(" | ", samples.Take(6).Select(s => s.ToString()));
            return $"{name}: total={samples.Count} pen={penCount} touch={touchCount} mouse={mouseCount} "
                + $"hwnd={hwnd} failure={failure ?? "none"}\n    {detail}";
        }
    }

    private static void InjectTouch(int x, int y, uint flags)
    {
        var info = new PointerTouchInfo
        {
            PointerInfo = new PointerInterop.PointerInfo
            {
                PointerType = PointerInterop.PointerTypeTouch,
                PointerFlags = flags,
                PixelLocation = new PointerInterop.Point { X = x, Y = y },
                PixelLocationRaw = new PointerInterop.Point { X = x, Y = y },
                HimetricLocation = new PointerInterop.Point { X = x * 254 / 10, Y = y * 254 / 10 },
                HimetricLocationRaw = new PointerInterop.Point { X = x * 254 / 10, Y = y * 254 / 10 },
                Time = (uint)Environment.TickCount
            },
            TouchMask = 4,
            Pressure = 32000,
            ContactArea = new TouchRect { Left = x - 2, Top = y - 2, Right = x + 2, Bottom = y + 2 },
            ContactAreaRaw = new TouchRect { Left = x - 2, Top = y - 2, Right = x + 2, Bottom = y + 2 }
        };

        if (!InjectTouchInput(1, new[] { info }))
            Console.WriteLine("  InjectTouchInput failed: " + new Win32Exception(Marshal.GetLastWin32Error()).Message);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TouchRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointerTouchInfo
    {
        public PointerInterop.PointerInfo PointerInfo;
        public uint TouchFlags;
        public uint TouchMask;
        public TouchRect ContactArea;
        public TouchRect ContactAreaRaw;
        public uint Orientation;
        public uint Pressure;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InitializeTouchInjection(uint maxCount, int mode);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InjectTouchInput(uint count, [In] PointerTouchInfo[] contacts);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr window);
}

