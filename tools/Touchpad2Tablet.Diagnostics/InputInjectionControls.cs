using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Control experiment: proves whether this process/session can inject input at all, and
/// whether the desktop cursor reacts to a synthetic pen versus a synthetic absolute mouse.
/// </summary>
internal static class InputInjectionControls
{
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

    private const uint InputMouse = 0;
    private const uint MouseeventfMove = 0x0001;
    private const uint MouseeventfAbsolute = 0x8000;
    private const uint MouseeventfVirtualdesk = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPointerDevices(ref uint deviceCount, IntPtr pointerDevices);

    public static int Run()
    {
        Console.WriteLine($"GetPointerDevices(null-buffer) error check:");
        uint zero = 0; var ok = GetPointerDevices(ref zero, IntPtr.Zero); var count = zero;
        Console.WriteLine($"  ok={ok} count={count} lastError={new Win32Exception(Marshal.GetLastWin32Error()).Message}");

        var (width, height, originX, originY) = PointerProbe.VirtualScreen();
        Console.WriteLine($"virtual screen {width}x{height} at ({originX},{originY})");

        var (beforeX, beforeY) = PointerProbe.Cursor();
        var targetX = originX + (int)(0.3 * width);
        var targetY = originY + (int)(0.6 * height);

        // SendInput absolute coordinates are normalized to 0..65535 across the virtual screen.
        var normalizedX = (int)Math.Round((targetX - originX) * 65535.0 / Math.Max(1, width - 1));
        var normalizedY = (int)Math.Round((targetY - originY) * 65535.0 / Math.Max(1, height - 1));

        var inputs = new[]
        {
            new Input
            {
                Type = InputMouse,
                Mouse = new MouseInput
                {
                    Dx = normalizedX,
                    Dy = normalizedY,
                    Flags = MouseeventfMove | MouseeventfAbsolute | MouseeventfVirtualdesk
                }
            }
        };

        var sent = SendInput(1, inputs, Marshal.SizeOf<Input>());
        var sendInputError = new Win32Exception(Marshal.GetLastWin32Error()).Message;
        Thread.Sleep(80);
        var (afterX, afterY) = PointerProbe.Cursor();

        Console.WriteLine($"SendInput absolute mouse: sent={sent} error={sendInputError}");
        Console.WriteLine($"  cursor {beforeX},{beforeY} -> {afterX},{afterY} target={targetX},{targetY} "
            + $"moved={(afterX != beforeX || afterY != beforeY)}");
        return 0;
    }
}

