using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// Reversible filter that stops the physical touchpad's relative mouse movement from fighting the
/// virtual pen while the pen is active. It is deliberately narrow:
///   * only WM_MOUSEMOVE is ever considered,
///   * events already flagged as injected are never touched,
///   * an event whose position matches the pen's current absolute position is passed through,
///     so the pen's own promoted pointer event is never swallowed,
///   * suppression only happens while a single-finger contact is being translated,
///   * any hook or interop error fails open (nothing is swallowed).
/// The hook lives on its own message-pumping thread and is removed on dispose.
/// </summary>
public sealed class NativeMouseGate : IDisposable
{
    private const int WhMouseLl = 14;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;
    private const int LlmhfInjected = 0x00000001;

    // Position tolerance (pixels) when deciding whether an event belongs to the virtual pen.
    private const int PenPositionTolerance = 3;

    private readonly ManualResetEventSlim _ready = new();
    private readonly object _state = new();
    private Thread? _thread;
    private IntPtr _hook;
    private uint _threadId;
    private volatile bool _stop;
    private bool _disposed;

    private volatile bool _enabled;
    private volatile bool _penInContact;
    private volatile bool _penOnlyMode;
    private int _penX;
    private int _penY;
    private long _lastPenOutputTicks;

    private long _suppressed;
    private long _passed;

    public long SuppressedCount => Interlocked.Read(ref _suppressed);
    public long PassedCount => Interlocked.Read(ref _passed);
    public bool IsInstalled => _hook != IntPtr.Zero;
    public string? LastError { get; private set; }

    public static NativeMouseGate? TryInstall(out string error)
    {
        var gate = new NativeMouseGate();
        gate._thread = new Thread(gate.Run)
        {
            IsBackground = true,
            Name = "NativeMouseGate"
        };
        gate._thread.Start();

        if (!gate._ready.Wait(TimeSpan.FromSeconds(5)))
        {
            error = "鼠标来源过滤器启动超时。";
            gate.Dispose();
            return null;
        }

        if (gate._hook == IntPtr.Zero)
        {
            error = gate.LastError ?? "无法安装鼠标监听。";
            gate.Dispose();
            return null;
        }

        error = string.Empty;
        return gate;
    }

    /// <summary>Turns filtering on/off without removing the hook.</summary>
    public void SetEnabled(bool enabled) => _enabled = enabled;

    /// <summary>Latest pen contact state and the absolute position it was sent to.</summary>
    public void UpdatePen(bool inContact, int screenX, int screenY, bool wroteReport)
    {
        _penInContact = inContact;
        lock (_state)
        {
            _penX = screenX;
            _penY = screenY;
        }

        if (wroteReport)
            Interlocked.Exchange(ref _lastPenOutputTicks, Environment.TickCount64);
    }

    /// <summary>
    /// Pen-only mode for applications that consume WM_POINTER pens natively (osu!lazer): Windows
    /// additionally promotes pen contact to legacy left-button mouse input, which makes every
    /// pen-down stroke look like a click-drag. In this mode the promoted button events that
    /// originate at the pen position are swallowed, so the application only sees the pen stream.
    /// Legacy-only applications (osu!stable) must keep this disabled because their clicks come
    /// from exactly those promoted events.
    /// </summary>
    public void SetPenOnlyMode(bool enabled) => _penOnlyMode = enabled;

    private void Run()
    {
        try
        {
            _threadId = GetCurrentThreadId();
            _hook = SetWindowsHookEx(WhMouseLl, HookProc, IntPtr.Zero, 0);
            if (_hook == IntPtr.Zero)
                LastError = "SetWindowsHookEx(WH_MOUSE_LL) 失败：" + new Win32Exception(Marshal.GetLastWin32Error()).Message;
        }
        catch (Exception ex)
        {
            LastError = "鼠标来源过滤器异常：" + ex.Message;
        }

        _ready.Set();
        if (_hook == IntPtr.Zero)
            return;

        try
        {
            while (!_stop && GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessage(ref message);
            }
        }
        finally
        {
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }
    }

    private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code < 0 || !_enabled)
            return CallNextHookEx(_hook, code, wParam, lParam);

        var kind = wParam.ToInt64() switch
        {
            WmMouseMove => MouseGateMessage.Move,
            WmLButtonDown => MouseGateMessage.LeftButtonDown,
            WmLButtonUp => MouseGateMessage.LeftButtonUp,
            _ => MouseGateMessage.Other
        };

        if (kind == MouseGateMessage.Other || (kind != MouseGateMessage.Move && !_penOnlyMode))
            return CallNextHookEx(_hook, code, wParam, lParam);

        try
        {
            // MSLLHOOKSTRUCT (x64): pt(8) mouseData(4) flags(4) time(4) pad(4) dwExtraInfo(8).
            var flags = Marshal.ReadInt32(lParam, 12);
            var extraInfo = Marshal.ReadInt64(lParam, 24);

            int penX, penY;
            lock (_state)
            {
                penX = _penX;
                penY = _penY;
            }

            var input = new MouseGateInput(
                kind,
                Marshal.ReadInt32(lParam, 0),
                Marshal.ReadInt32(lParam, 4),
                extraInfo,
                Injected: (flags & LlmhfInjected) != 0,
                PenInContact: _penInContact,
                PenX: penX,
                PenY: penY,
                PenOnlyMode: _penOnlyMode,
                PositionTolerance: PenPositionTolerance);

            if (!MouseGatePolicy.ShouldSuppress(in input))
            {
                if (kind == MouseGateMessage.Move)
                    Interlocked.Increment(ref _passed);
                return CallNextHookEx(_hook, code, wParam, lParam);
            }

            Interlocked.Increment(ref _suppressed);
            return new IntPtr(1);
        }
        catch
        {
            // Any failure must fail open: an unsuppressed move is harmless, a stuck filter is not.
            return CallNextHookEx(_hook, code, wParam, lParam);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _enabled = false;
        _stop = true;

        if (_threadId != 0)
            PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, UIntPtr.Zero, IntPtr.Zero);

        if (_thread is { } thread && Thread.CurrentThread != thread)
            thread.Join(TimeSpan.FromSeconds(2));

        _thread = null;
        _ready.Dispose();
        Debug.WriteLine($"NativeMouseGate disposed: suppressed={SuppressedCount} passed={PassedCount}");
    }

    private delegate IntPtr HookDelegate(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr Window;
        public uint Id;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hookId, HookDelegate callback, IntPtr module, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Message message, IntPtr window, uint filterMin, uint filterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Message message);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Message message);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint threadId, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
