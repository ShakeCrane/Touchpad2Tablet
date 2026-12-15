// ---------------------------------------------------------------------------------------------------
// Patched copy of the OpenTabletDriver "AsusTouchpad" reader, vendored so the repository - not a git
// submodule's working tree - is what the build actually compiles.
//
// Upstream: OpenTabletDriver (LGPL-3.0, see LICENSE-OpenTabletDriver-LGPL-3.0.txt in the release package).
// Local changes, all in service of other vendors' touchpads:
//   * frame assembly prefers slots that are actually in contact instead of taking the first N by link order
//     (hybrid-mode devices report one contact per frame on an arbitrary link);
//   * a device that declares a single report id but delivers buffers without the id byte is decoded using
//     that id, instead of silently producing nothing;
//   * runtime counters so the diagnostic report can say why a device produced no touch points.
// ---------------------------------------------------------------------------------------------------
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace AsusTouchpad;
public sealed partial class TouchpadDevice : IDisposable
{
    public IntPtr Handle;
    public string Path = "";
    public IntPtr Descriptor;
    public readonly List<Axis> Axes = new();
    public record Axis(ushort Link, ushort Usage, int Min, int Max, int PhysicalMin, int PhysicalMax, uint Units, int Exponent, byte ReportId = 0, int BitSize = 16);
    public void Dispose()
    {
        if (Descriptor != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(Descriptor);
            Descriptor = IntPtr.Zero;
        }
    }

    public override string ToString() => Path + "\n" + string.Join("\n", Axes);
}

/// <summary>
/// One contact: <paramref name="X"/>/<paramref name="Y"/> are the normalised 0..65535 values, and the raw
/// usages are kept alongside so a diagnostic sample is always self-consistent.
/// </summary>
public readonly record struct TouchPoint(uint Id, ushort X, ushort Y, uint RawX = 0, uint RawY = 0);
public static class TouchpadControl
{
    public static volatile bool Enabled = true;
    public static long LastContact;
    public static void Reset()
    {
        Interlocked.Exchange(ref LastContact, 0);
        Interlocked.Exchange(ref lastOutput, 0);
    }

    private static long lastOutput;
    public static void NotifyAbsoluteOutput() => Interlocked.Exchange(ref lastOutput, Environment.TickCount64);
    public static bool ShouldSuppress => Enabled && Environment.TickCount64 - Interlocked.Read(ref LastContact) < 100 && Environment.TickCount64 - Interlocked.Read(ref lastOutput) < 100;
}

public static partial class TouchpadNative
{
    const int Success = 0x110000;
    [StructLayout(LayoutKind.Sequential)]
    struct RawDevice
    {
        public IntPtr Handle;
        public uint Type;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint GetRawInputDeviceList([Out] RawDevice[]? list, ref uint count, uint size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);
    [DllImport("hid.dll")]
    static extern int HidP_GetCaps(IntPtr data, IntPtr caps);
    [DllImport("hid.dll")]
    static extern int HidP_GetValueCaps(int type, IntPtr caps, ref ushort count, IntPtr data);
    [DllImport("hid.dll")]
    static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr data, byte[] report, uint length);
    [DllImport("hid.dll")]
    static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint count, IntPtr data, byte[] report, uint length);
    public static ushort Normalize(uint value, int min, int max) => max <= min ? throw new ArgumentException("Invalid axis bounds") : (ushort)Math.Round(Math.Clamp(((double)value - min) / (max - min), 0, 1) * 65535);
    public static uint ContactCount(TouchpadDevice device, byte[] report)
    {
        return HidP_GetUsageValue(0, 13, 0, 0x54, out uint count, device.Descriptor, report, (uint)report.Length) == Success ? count : 0;
    }

    public static List<TouchPoint> Parse(TouchpadDevice device, byte[] report)
    {
        var points = new List<TouchPoint>();
        foreach (var x in device.Axes.Where(a => a.Usage == 0x30))
        {
            var y = device.Axes.FirstOrDefault(a => a.Link == x.Link && a.Usage == 0x31);
            if (y == null)
                continue;
            ushort[] buttons = new ushort[32];
            uint count = 32;
            if (HidP_GetUsages(0, 13, x.Link, buttons, ref count, device.Descriptor, report, (uint)report.Length) != Success)
                continue;
            if (!buttons.Take((int)count).Contains((ushort)0x42))
                continue;
            if (!buttons.Take((int)count).Contains((ushort)0x47))
                continue;
            if (HidP_GetUsageValue(0, 1, x.Link, 0x30, out uint vx, device.Descriptor, report, (uint)report.Length) != Success || HidP_GetUsageValue(0, 1, x.Link, 0x31, out uint vy, device.Descriptor, report, (uint)report.Length) != Success || HidP_GetUsageValue(0, 13, x.Link, 0x51, out uint id, device.Descriptor, report, (uint)report.Length) != Success)
                continue;
            points.Add(new(id, Normalize(vx, x.Min, x.Max), Normalize(vy, y.Min, y.Max)));
        }

        return points;
    }
}

/// <summary>Whether this process ever managed to register for raw touchpad input, and why not.</summary>
public readonly record struct RegistrationResult(bool Attempted, bool Succeeded, int Win32Error);

/// <summary>The first report of a session that decoded into at least one contact.</summary>
public sealed record ContactReport(byte[] Bytes, int Points, DateTimeOffset AtUtc);

public sealed class TouchpadReceiver : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct InputDevice
    {
        public ushort Page, Usage;
        public uint Flags;
        public IntPtr Target;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct WindowClass
    {
        public uint Style;
        public WndProc Proc;
        public int ClassExtra, WindowExtra;
        public IntPtr Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Message
    {
        public IntPtr Window;
        public uint Id;
        public UIntPtr W;
        public IntPtr L;
        public uint Time;
        public int X, Y;
        public uint Private;
    }

    delegate IntPtr WndProc(IntPtr window, uint message, UIntPtr w, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern ushort RegisterClass(ref WindowClass cls);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr DefWindowProc(IntPtr h, uint msg, UIntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern int GetMessage(out Message m, IntPtr h, uint min, uint max);
    [DllImport("user32.dll")]
    static extern IntPtr DispatchMessage(ref Message m);
    [DllImport("user32.dll")]
    static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr h, uint m, UIntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern void PostQuitMessage(int code);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool UnregisterClass(string name, IntPtr instance);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string? name);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterRawInputDevices(InputDevice[] devices, uint count, uint size);
    [DllImport("user32.dll", SetLastError = true)]
    static extern uint GetRawInputData(IntPtr raw, uint command, IntPtr data, ref uint size, uint header);
    delegate IntPtr MouseProc(int code, UIntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int id, MouseProc proc, IntPtr module, uint thread);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hook, int code, UIntPtr message, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window, int id);
    readonly bool integration;
    readonly bool suppressRelative;
    readonly MouseProc mouseProc;
    IntPtr mouseHook;
    IntPtr MouseHook(int code, UIntPtr message, IntPtr data)
    {
        if (code >= 0 && message.ToUInt64() == 0x200 && (Marshal.ReadInt32(data, 12) & 1) == 0 && TouchpadControl.ShouldSuppress)
            return new IntPtr(1);
        return CallNextHookEx(mouseHook, code, message, data);
    }

    readonly TouchpadSession session;
    readonly Func<bool>? canChoose;
    public TouchpadDevice ActiveDevice => session.Active;
    readonly Thread thread;
    readonly ManualResetEventSlim ready = new();
    readonly WndProc proc;
    IntPtr window;
    Exception? startup;
    bool disposed;
    public event Action<byte[], List<TouchPoint>>? Report;
    /// <summary>First raw input report seen, kept for the diagnostic report.</summary>
    /// <summary>False when another program already owns the emergency hotkey; input still works.</summary>
    public event Action? MappingToggled;
    public bool HotkeyRegistered { get; private set; } = true;

    /// <summary>False when the optional relative-movement hook could not be installed.</summary>
    public bool HookInstalled { get; private set; } = true;

    /// <summary>Win32 error from the failed hook install, or 0.</summary>
    public int HookError { get; private set; }

    /// <summary>Win32 error from the failed hotkey registration, or 0.</summary>
    public int HotkeyError { get; private set; }

    public byte[]? FirstRawReport => Volatile.Read(ref firstRawReport);

    /// <summary>
    /// Every raw report the device sent, including the ones the decoder could not turn into a frame. The gap
    /// between this and the frame count is what the "decode-failed" verdict is about.
    /// </summary>
    public long RawReportCount => Interlocked.Read(ref rawReportCount);

    byte[]? firstRawReport;
    long rawReportCount;

    /// <summary>
    /// First report that decoded into at least one contact, with the result. The very first report of a session
    /// is usually an idle frame, which made it useless as evidence.
    /// </summary>
    public ContactReport? FirstContactReport => Volatile.Read(ref firstContactReport);

    ContactReport? firstContactReport;

    /// <summary>Outcome of the last RegisterRawInputDevices call, with its Win32 error code.</summary>
    public static RegistrationResult LastRegistration { get; private set; } = new(false, false, 0);

    public event Action<Exception>? Error;
    public event Action<TouchFrame>? Frame;
    public event Action? Removed;
    public TouchpadReceiver(TouchpadDevice device, bool integration = false, bool suppressRelative = true,
        IEnumerable<TouchpadDevice>? alternatives = null, Func<bool>? canChoose = null)
    {
        session = new TouchpadSession(device, alternatives);
        this.canChoose = canChoose;
        this.integration = integration;
        this.suppressRelative = suppressRelative;
        mouseProc = MouseHook;
        proc = WindowProc;
        thread = new Thread(Run)
        {
            IsBackground = true,
            Name = "Precision touchpad Raw Input"
        };
        thread.Start();
        if (!ready.Wait(10000))
            throw new TimeoutException("Raw Input startup");
        if (startup != null)
            throw new InvalidOperationException("Raw Input startup failed", startup);
    }

    /// <summary>
    /// The reader thread. Two very different kinds of failure live in here:
    ///
    /// **Fatal** (throw): the window class, the hidden window, or the Raw Input registration. Without any of them
    /// there is no input at all, so the receiver must fail loudly and let the app retry with a cooldown.
    ///
    /// **Survivable** (record and continue): the emergency hotkey and the optional relative-movement hook. Both are
    /// conveniences; losing them must cost that convenience and nothing else. They were fatal once, which turned
    /// "another program owns Ctrl+Alt+F12" into "the tablet does not work at all".
    ///
    /// Adding a new <c>throw</c> here? Decide which column it belongs to first - a test enforces that the list of
    /// fatal throws does not grow unnoticed.
    /// </summary>
    void Run()
    {
        string name = "AsusTouchpad_" + Guid.NewGuid().ToString("N");
        IntPtr module = GetModuleHandle(null);
        bool registered = false;
        try
        {
            var cls = new WindowClass
            {
                Proc = proc,
                Instance = module,
                Name = name
            };
            if (RegisterClass(ref cls) == 0)
                throw new Win32Exception();
            registered = true;
            window = CreateWindowEx(0, name, "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, module, IntPtr.Zero);
            if (window == IntPtr.Zero)
                throw new Win32Exception();
            var registeredRaw = RegisterRawInputDevices(
                new[] { new InputDevice { Page = 13, Usage = 5, Flags = 0x2100, Target = window } },
                1, (uint)Marshal.SizeOf<InputDevice>());
            LastRegistration = new RegistrationResult(true, registeredRaw, registeredRaw ? 0 : Marshal.GetLastWin32Error());
            if (!registeredRaw)
                throw new Win32Exception();
            if (integration)
            {
                if (suppressRelative)
                {
                    // Same rule as the hotkey: a hook that cannot be installed costs the feature, not the input.
                    // (The app passes suppressRelative: false and filters with NativeMouseGate instead, but this
                    // path is public API of the reader and must not abort the whole thread.)
                    mouseHook = SetWindowsHookEx(14, mouseProc, module, 0);
                    if (mouseHook == IntPtr.Zero)
                    {
                        HookInstalled = false;
                        HookError = Marshal.GetLastWin32Error();
                    }
                }

                // Another program may already own Ctrl+Alt+F12. Losing the shortcut is annoying; losing the
                // pen entirely because of it is not acceptable, so this failure is recorded and survived.
                if (!RegisterHotKey(window, 1, 0x4003, 0x7B))
                {
                    HotkeyRegistered = false;
                    HotkeyError = Marshal.GetLastWin32Error();
                }
                else
                {
                    HotkeyRegistered = true;
                }
            }

            ready.Set();
            int status;
            while ((status = GetMessage(out var msg, IntPtr.Zero, 0, 0)) > 0)
                DispatchMessage(ref msg);
            if (status < 0)
                throw new Win32Exception();
        }
        catch (Exception ex)
        {
            startup = ex;
            Error?.Invoke(ex);
        }
        finally
        {
            try { ready.Set(); } catch (ObjectDisposedException) { }
            if (mouseHook != IntPtr.Zero)
                UnhookWindowsHookEx(mouseHook);
            if (integration && window != IntPtr.Zero)
                UnregisterHotKey(window, 1);
            if (window != IntPtr.Zero)
            {
                DestroyWindow(window);
                window = IntPtr.Zero;
            }

            if (registered)
                UnregisterClass(name, module);
        }
    }

    IntPtr WindowProc(IntPtr h, uint msg, UIntPtr w, IntPtr l)
    {
        if (msg == 0x0010)
        {
            PostQuitMessage(0);
            return IntPtr.Zero;
        }

        if (msg == 0x312 && integration)
        {
            TouchpadControl.Enabled = !TouchpadControl.Enabled;
            TouchpadControl.Reset();
            Frame?.Invoke(new TouchFrame(new(), 0, null));
            MappingToggled?.Invoke();
            Report?.Invoke(Array.Empty<byte>(), new List<TouchPoint>());
            return IntPtr.Zero;
        }

        if (msg == 0xfe && w.ToUInt64() == 2 && session.Remove(l))
        {
            TouchpadControl.Reset();
            Removed?.Invoke();
        }

        if (msg == 0xff)
        {
            try
            {
                Read(l);
            }
            catch (Exception ex)
            {
                Error?.Invoke(ex);
            }
        }

        return DefWindowProc(h, msg, w, l);
    }

    private byte[]? reportBuffer;

    unsafe void Read(IntPtr raw)
    {
        uint size = 0, header = (uint)(8 + 2 * IntPtr.Size);
        if (GetRawInputData(raw, 0x10000003, IntPtr.Zero, ref size, header) == uint.MaxValue || size < header + 8 || size > 1048576)
            return;
        const int smallPacket = 512;
        byte* local = stackalloc byte[smallPacket];
        var heap = size > smallPacket;
        IntPtr buffer = heap ? Marshal.AllocHGlobal((int)size) : (IntPtr)local;
        try
        {
            if (GetRawInputData(raw, 0x10000003, buffer, ref size, header) == uint.MaxValue)
                throw new Win32Exception();
            if (size < (uint)(header + 8))
            {
                session.Active.ShortPackets++;
                return;
            }

            var device = Marshal.ReadInt32(buffer) == 2 ? session.Resolve(Marshal.ReadIntPtr(buffer, 8)) : null;
            if (device is null)
            {
                // Reports for another handle: the usual reason a device that works in Windows produces
                // nothing here (a different collection of the same HID stack was selected).
                session.Active.HandleMismatchDrops++;
                return;
            }

            int length = Marshal.ReadInt32(buffer, (int)header), count = Marshal.ReadInt32(buffer, (int)header + 4);
            if (length <= 0 || count < 0 || (long)length * count > size - header - 8)
            {
                device.MalformedReports++;
                return;
            }

            if (length != device.InputLength)
                device.UnexpectedReportLengths++;
            for (int i = 0; i < count; i++)
            {
                // A subscriber may retain a raw packet. Otherwise reuse this reader's private scratch space.
                var reportHandler = Report;
                var bytes = reportHandler != null || length > 4096 ? new byte[length]
                    : reportBuffer?.Length == length ? reportBuffer : reportBuffer = new byte[length];
                Marshal.Copy(IntPtr.Add(buffer, (int)header + 8 + i * length), bytes, 0, length);

                // Counters for the diagnostic report: how many raw reports arrive at all, and what the
                // decoder made of them. Without these a report cannot say why a device produced no touch.
                device.RawReports++;
                device.ObservedReportLength ??= length;
                device.LastReportAtUtc = DateTimeOffset.UtcNow;
                if (device.FirstReportAtUtc is null)
                    device.FirstReportAtUtc = device.LastReportAtUtc;
                var previous = session.Active;
                var decoded = TouchpadNative.Decode(device, bytes);
                if (decoded is { } candidate && !session.Accept(device, candidate, canChoose?.Invoke() ?? true))
                    continue;
                if (session.Active != device) continue;
                if (previous != device)
                {
                    Volatile.Write(ref firstRawReport, null);
                    Volatile.Write(ref firstContactReport, null);
                }
                Interlocked.Increment(ref rawReportCount);
                if (Volatile.Read(ref firstRawReport) is null)
                    Volatile.Write(ref firstRawReport, (byte[])bytes.Clone());
                if (decoded is { } frame)
                {
                    if (frame.Points.Count > 0 && Volatile.Read(ref firstContactReport) is null)
                    {
                        Volatile.Write(ref firstContactReport,
                            new ContactReport((byte[])bytes.Clone(), frame.Points.Count, DateTimeOffset.UtcNow));
                    }

                    if (frame.Points.Count == 0)
                        device.EmptyFrames++;
                    if (frame.ContactCount > device.MaxContactsSeen)
                        device.MaxContactsSeen = frame.ContactCount;
                    // Push reports the contacts it saw and derives the count from them, so a single point
                    // is the only thing that matters here.
                    if (frame.Points.Count == 1)
                        Interlocked.Exchange(ref TouchpadControl.LastContact, Environment.TickCount64);
                    else
                        TouchpadControl.Reset();
                    Frame?.Invoke(frame);
                    reportHandler?.Invoke(bytes, frame.Points.ToList());
                }
            }
        }
        finally
        {
            if (heap) Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>False when the reader had to be abandoned; the caller must not free shared sinks inline.</summary>
    public bool DisposedCleanly { get; private set; } = true;

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (window != IntPtr.Zero)
            PostMessage(window, 0x10, UIntPtr.Zero, IntPtr.Zero);

        var joined = true;
        if (Thread.CurrentThread != thread)
        {
            // Bounded: the reader can be blocked inside a synchronous HID write, and this runs on the UI
            // thread. Waiting for ever here froze the whole window; two seconds is the same budget the mouse
            // filter uses.
            joined = thread.Join(2000);
            if (!joined)
                System.Diagnostics.Trace.WriteLine("touchpad reader did not stop within 2s");
        }

        DisposedCleanly = joined;

        // Freeing the event while the abandoned thread can still reach its finally block would make that
        // thread throw ObjectDisposedException on the way out: an unhandled exception that ends the process.
        if (joined)
            ready.Dispose();
    }
}