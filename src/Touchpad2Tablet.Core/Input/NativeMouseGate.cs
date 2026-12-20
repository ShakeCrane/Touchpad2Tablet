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
    /// <summary>
    /// Where the gate's warnings go. Wired to the application log at startup: a leaked global hook is invisible
    /// until input starts behaving oddly, so the one message about it has to survive a release build.
    /// </summary>
    public static Action<string>? Log;

    /// <summary>
    /// True once the hook thread has really exited and the hook is gone. False means the old hook is still
    /// installed and filtering: installing a second one would double-filter every mouse message.
    /// </summary>
    public bool IsShutDown => Volatile.Read(ref _exited) != 0;

    /// <summary>Set by the hook thread itself as it leaves, so "is it gone" does not depend on a Join race.</summary>
    private int _exited;


    private const int WhMouseLl = 14;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;
    private const int LlmhfInjected = 0x00000001;

    /// <summary>When no pen report has been written for this long the filter stops filtering.</summary>
    private const int PenOutputTimeoutMs = 250;

    // Position tolerance (pixels) when deciding whether an event belongs to the virtual pen.
    private const int PenPositionTolerance = 3;

    private readonly ManualResetEventSlim _ready = new();
    private Thread? _thread;
    private IntPtr _hook;
    /// <summary>
    /// Kept in a field on purpose: SetWindowsHookEx stores only a function pointer, so an inline
    /// delegate can be garbage collected and the next mouse message would jump into freed memory.
    /// </summary>
    private readonly HookDelegate _hookProc;
    private uint _threadId;
    private volatile bool _stop;
    private bool _disposed;

    private volatile bool _enabled;
    private volatile bool _penActive;
    private volatile bool _penOnlyMode;
    /// <summary>
    /// The pen position as one 64-bit word (x in the high half, y in the low half), written and read with
    /// Interlocked so the hook never has to take a lock. A per-message lock inside a system-wide hook is
    /// paid for by every mouse in the session.
    /// </summary>
    private long _penSnapshot;
    private long _lastPenOutputTicks;

    private long _suppressed;
    private long _passed;
    private long _promoted;
    private long _suppressedAwayFromPen;
    private long _suppressedPromotedButton;
    private long _passedAtPen;

    private NativeMouseGate()
    {
        // Rooting the delegate here (rather than at the SetWindowsHookEx call site) is what keeps the
        // unmanaged hook from jumping into collected memory after a garbage collection.
        _hookProc = HookProc;
    }

    public long SuppressedCount => Interlocked.Read(ref _suppressed);
    public long PassedCount => Interlocked.Read(ref _passed);

    /// <summary>
    /// How many mouse messages the system reported as synthesized from touch/pen input. It is the
    /// only cross-process evidence that the virtual pen's promoted legacy events really reach the
    /// foreground application, which is the path osu!stable uses for both cursor and clicks.
    /// </summary>
    public long PromotedCount => Interlocked.Read(ref _promoted);

    /// <summary>Messages dropped because they were the touchpad's own relative movement, away from the pen.</summary>
    public long SuppressedAwayFromPen => Interlocked.Read(ref _suppressedAwayFromPen);

    /// <summary>Promoted buttons dropped in pen-only mode (legacy applications consume the pen instead).</summary>
    public long SuppressedPromotedButton => Interlocked.Read(ref _suppressedPromotedButton);

    /// <summary>Movement that landed exactly on the pen position and was let through.</summary>
    public long PassedAtPenCount => Interlocked.Read(ref _passedAtPen);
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
            error = L10n.T("过滤器线程启动超时。");
            gate.Dispose();
            return null;
        }

        if (gate._hook == IntPtr.Zero)
        {
            error = gate.LastError ?? L10n.T("无法安装鼠标监听。");
            gate.Dispose();
            return null;
        }

        error = string.Empty;
        return gate;
    }

    /// <summary>Turns filtering on/off without removing the hook.</summary>
    public void SetEnabled(bool enabled) => _enabled = enabled;

    /// <summary>
    /// Records the absolute position the pen was just sent to. This is what marks the pen as the
    /// active cursor source: while it is writing, the touchpad's own relative movement is filtered.
    /// </summary>
    public void UpdatePen(int screenX, int screenY, bool wroteReport)
    {
        // One atomic store instead of a lock: the hook may read this for every mouse message in the
        // session, while this path only runs once per pen frame.
        var packed = ((long)screenX << 32) | (uint)screenY;
        Interlocked.Exchange(ref _penSnapshot, packed);

        if (wroteReport)
        {
            Interlocked.Exchange(ref _lastPenOutputTicks, Environment.TickCount64);
            _penActive = true;
        }
    }

    /// <summary>Stops filtering: no pen report is being produced any more.</summary>
    public void ReleasePen() => _penActive = false;

    /// <summary>
    /// True while the pen is the live cursor source. Reports arriving in a burst keep it alive;
    /// if no report arrives for <see cref="PenOutputTimeoutMs"/> the filter lets everything through
    /// again, so a dropped final frame can never leave the mouse filtered.
    /// </summary>
    private bool IsPenActive =>
        _penActive && Environment.TickCount64 - Interlocked.Read(ref _lastPenOutputTicks) <= PenOutputTimeoutMs;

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
            _hook = SetWindowsHookEx(WhMouseLl, _hookProc, IntPtr.Zero, 0);
            if (_hook == IntPtr.Zero)
                LastError = L10n.T("SetWindowsHookEx(WH_MOUSE_LL) 失败：") + new Win32Exception(Marshal.GetLastWin32Error()).Message;
        }
        catch (Exception ex)
        {
            LastError = L10n.T("过滤器异常：") + ex.Message;
        }

        try { _ready.Set(); } catch (ObjectDisposedException) { }
        if (_hook == IntPtr.Zero)
        {
            Volatile.Write(ref _exited, 1);
            return;
        }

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

            // The last thing this thread does: from here on, "is the filter gone" has an honest answer.
            Volatile.Write(ref _exited, 1);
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

        if (kind == MouseGateMessage.Other)
            return CallNextHookEx(_hook, code, wParam, lParam);

        try
        {
            // MSLLHOOKSTRUCT (x64): pt(8) mouseData(4) flags(4) time(4) pad(4) dwExtraInfo(8).
            var flags = Marshal.ReadInt32(lParam, 12);
            var extraInfo = Marshal.ReadInt64(lParam, 24);

            if (MouseGatePolicy.IsPromotedPointer(extraInfo))
                Interlocked.Increment(ref _promoted);

            // Button filtering only exists for applications that read the pen themselves; otherwise
            // the hook stays out of the way entirely.
            if (kind != MouseGateMessage.Move && !_penOnlyMode)
                return CallNextHookEx(_hook, code, wParam, lParam);

            var snapshot = Interlocked.Read(ref _penSnapshot);
            var penX = unchecked((int)(snapshot >> 32));
            var penY = unchecked((int)(snapshot & 0xFFFFFFFF));

            var input = new MouseGateInput(
                kind,
                Marshal.ReadInt32(lParam, 0),
                Marshal.ReadInt32(lParam, 4),
                extraInfo,
                Injected: (flags & LlmhfInjected) != 0,
                PenActive: IsPenActive,
                PenX: penX,
                PenY: penY,
                PenOnlyMode: _penOnlyMode,
                PositionTolerance: PenPositionTolerance);

            var decision = MouseGatePolicy.Decide(in input);
            if (!decision.Suppress)
            {
                if (kind == MouseGateMessage.Move)
                    Interlocked.Increment(ref _passed);
                if (decision.Reason == MouseGateReason.AtPen)
                    Interlocked.Increment(ref _passedAtPen);
                return CallNextHookEx(_hook, code, wParam, lParam);
            }

            Interlocked.Increment(ref _suppressed);
            switch (decision.Reason)
            {
                case MouseGateReason.AwayFromPen:
                    Interlocked.Increment(ref _suppressedAwayFromPen);
                    break;
                case MouseGateReason.PromotedButton:
                    Interlocked.Increment(ref _suppressedPromotedButton);
                    break;
            }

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
        {
            // The thread signals _ready before GetMessage creates its queue, so this post can lose
            // the race with ERROR_INVALID_THREAD_ID. Retry briefly instead of leaking a global hook.
            for (var attempt = 0; attempt < 20; attempt++)
            {
                if (PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, UIntPtr.Zero, IntPtr.Zero))
                    break;
                Thread.Sleep(25);
            }
        }

        var joined = true;
        if (_thread is { } thread && Thread.CurrentThread != thread)
        {
            if (!thread.Join(TimeSpan.FromSeconds(2)))
            {
                // The hook is still installed and will keep filtering every mouse message. Say so instead of
                // silently forgetting it - a leaked global hook is invisible until input behaves oddly.
                Log?.Invoke($"NativeMouseGate: hook thread did not stop; hook={_hook} still installed");
                joined = false;
            }
        }

        // Only claim the thread is gone when it really is: nulling it after a timed-out join made IsShutDown always
        // true and turned the caller's "keep the surviving hook" branch into dead code.
        if (joined)
            _thread = null;

        // Deliberately not disposed: a hook thread that lost the Join race would hit Set() on a
        // disposed event and take the process down. The handle is released with the process.
        // (_ready is a ManualResetEventSlim; leaving it to the GC is the safe choice here.)
        Log?.Invoke($"NativeMouseGate disposed: suppressed={SuppressedCount} passed={PassedCount}");;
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
