using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// End-to-end proof for an output backend: inject a known pen path and record what an
/// independent receiver (a plain Win32 window) actually sees, plus what the system cursor does.
/// Includes a SendInput control so "nothing arrived" can be attributed to the pen path rather
/// than to the receiver window.
/// </summary>
internal static class PenVerifyProbe
{
    private const uint InputMouse = 0;
    private const uint MouseMove = 0x0001;
    private const uint MouseAbsolute = 0x8000;
    private const uint MouseVirtualDesk = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public MouseInput Mouse;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    public static int Run(string[] args)
    {
        var left = int.Parse(Value(args, "--left") ?? "200");
        var top = int.Parse(Value(args, "--top") ?? "200");
        var width = int.Parse(Value(args, "--width") ?? "500");
        var height = int.Parse(Value(args, "--height") ?? "350");

        var samples = new List<PointerSample>();
        using var sink = new PointerEventSink();
        sink.Sample += sample =>
        {
            lock (samples)
                samples.Add(sample);
        };

        sink.Start(left, top, width, height);
        Console.WriteLine($"receiver window ({left},{top}) {width}x{height}");
        Thread.Sleep(300);

        var centerX = left + width / 2;
        var centerY = top + height / 2;

        // Control: a real (injected) mouse move must be observed by the receiver window.
        MoveMouseAbsolute(centerX, centerY);
        Thread.Sleep(150);
        lock (samples)
        {
            Console.WriteLine($"control SendInput -> messages={samples.Count}: "
                + string.Join(" ; ", samples.Take(4)));
            samples.Clear();
        }

        var ice = OperatingSystem.IsWindows() ? Environment.OSVersion.Version.ToString() : "?";
        Console.WriteLine($"OS version {ice}");

        using var pen = SyntheticPenDevice.TryCreate(out var createError);
        if (pen is null)
        {
            Console.WriteLine("synthetic pen unavailable: " + createError);
            return 1;
        }

        Console.WriteLine("variant A: NEW|INRANGE hover, then down/move/up (same thread)");
        Inject(pen, centerX - 60, centerY - 40, SyntheticPenDevice.State.Down);
        for (var i = 1; i <= 4; i++)
            Inject(pen, centerX - 60 + i * 25, centerY - 40 + i * 15, SyntheticPenDevice.State.Move);
        Inject(pen, centerX + 40, centerY + 20, SyntheticPenDevice.State.Up);
        Thread.Sleep(300);
        DumpSamples(samples, "variant A");
        lock (samples) samples.Clear();

        Console.WriteLine("variant B: inject from a dedicated thread with a message loop");
        var threadSamples = new List<PointerSample>();
        var done = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            using var threadPen = SyntheticPenDevice.TryCreate(out var error);
            if (threadPen is null)
            {
                Console.WriteLine("  thread pen create failed: " + error);
                done.Set();
                return;
            }

            // Pump this thread's queue the way a UI thread would, while injecting.
            Inject(threadPen, centerX, centerY, SyntheticPenDevice.State.Down);
            for (var i = 1; i <= 4; i++)
                Inject(threadPen, centerX + i * 15, centerY + i * 10, SyntheticPenDevice.State.Move);
            Inject(threadPen, centerX + 60, centerY + 40, SyntheticPenDevice.State.Up);
            Thread.Sleep(150);
            done.Set();
        })
        { IsBackground = true, Name = "pen-inject-thread" };
        thread.Start();
        done.Wait(TimeSpan.FromSeconds(3));
        thread.Join(TimeSpan.FromSeconds(1));
        Thread.Sleep(200);
        DumpSamples(samples, "variant B");

        lock (samples)
        {
            var penMessages = samples.Count(s => s.PointerType == PointerInterop.PointerTypePen);
            var mouseMessages = samples.Count(s => s.PointerType == 0);
            Console.WriteLine($"summary: pen={penMessages} mouse={mouseMessages}");
        }

        return 0;
    }

    private static void DumpSamples(List<PointerSample> samples, string label)
    {
        lock (samples)
        {
            Console.WriteLine($"  {label}: {samples.Count} messages");
            foreach (var sample in samples.Take(30))
                Console.WriteLine("    " + sample);
        }
    }

    private static void Inject(SyntheticPenDevice pen, int x, int y, SyntheticPenDevice.State state)
    {
        var ok = pen.Inject(x, y, state, 700, out var error);
        if (!ok)
            Console.WriteLine($"  inject {state} ({x},{y}) failed: {error}");
        Thread.Sleep(12);
    }

    private static void MoveMouseAbsolute(int screenX, int screenY)
    {
        var (width, height, _, _) = PointerProbe.VirtualScreen();
        var normalizedX = (int)Math.Round(screenX * 65535.0 / Math.Max(1, width - 1));
        var normalizedY = (int)Math.Round(screenY * 65535.0 / Math.Max(1, height - 1));
        var inputs = new[]
        {
            new Input
            {
                Type = InputMouse,
                Mouse = new MouseInput
                {
                    Dx = normalizedX,
                    Dy = normalizedY,
                    Flags = MouseMove | MouseAbsolute | MouseVirtualDesk
                }
            }
        };

        SendInput(1, inputs, Marshal.SizeOf<Input>());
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
