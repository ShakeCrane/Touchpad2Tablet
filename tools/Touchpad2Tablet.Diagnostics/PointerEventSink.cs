using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>One message observed by <see cref="PointerEventSink"/>.</summary>
public sealed record PointerSample(
    string Message,
    int PointerType,
    uint PointerId,
    uint Flags,
    int X,
    int Y,
    uint Pressure,
    bool HasPressure,
    long SourceDevice = 0,
    long ExtraInfo = 0)
{
    /// <summary>
    /// Magic value Windows stores in the message's extra info when a legacy mouse message was
    /// synthesized ("promoted") from touch or pen input. This is the only reliable way to tell a
    /// promoted event from a real mouse event; position and timing heuristics are not.
    /// </summary>
    /// <summary>Same signature the mouse gate uses; kept as an alias so both cannot drift apart.</summary>
    public const long PointerPromotionSignature = Core.Input.MouseGatePolicy.PointerPromotionSignature;

    public bool IsPromotedPointerMessage => (ExtraInfo & 0xFFFFFF00L) == PointerPromotionSignature;

    public string TypeName => PointerType == 0
        ? "MOUSE"
        : PointerInterop.InputTypeName(PointerType);

    public override string ToString() =>
        $"{Message,-18} {TypeName,-8} id={PointerId} flags={PointerInterop.DescribeFlags(Flags)} "
        + $"({X},{Y})" + (HasPressure ? $" pressure={Pressure}" : string.Empty)
        + (SourceDevice != 0 ? $" src=0x{SourceDevice:X}" : string.Empty)
        + (ExtraInfo != 0 ? $" extra=0x{ExtraInfo:X}" + (IsPromotedPointerMessage ? " (promoted)" : string.Empty) : string.Empty);
}

/// <summary>
/// Independent receiver used to prove that injected pen input actually reaches a consumer.
/// The window is topmost and never activates, so it can verify output without stealing focus
/// from the application under test.
/// </summary>
public sealed class PointerEventSink : IDisposable
{
    private const uint WsPopup = 0x80000000;
    private const uint WsVisible = 0x10000000;
    private const uint WsExTopmost = 0x00000008;
    private const uint WsExToolWindow = 0x00000080;
    private const uint WsExNoActivate = 0x08000000;
    private const int SwShowNoActivate = 4;
    private const uint WmDestroy = 0x0002;
    private const uint WmClose = 0x0010;
    private const uint WmMouseMove = 0x0200;
    private const uint WmLButtonDown = 0x0201;
    private const uint WmLButtonUp = 0x0202;

    private readonly ManualResetEventSlim _ready = new();
    private Thread? _thread;
    private IntPtr _window;
    private Exception? _startupError;
    private string _className = string.Empty;
    private WndProcDelegate? _proc;
    private volatile bool _stop;
    private bool _disposed;

    public event Action<PointerSample>? Sample;

    /// <summary>
    /// When true (default) the window consumes WM_POINTER itself, which lets a test observe raw
    /// pen input without the OS also promoting it to mouse input. When false, pointer messages fall
    /// through to DefWindowProc so Windows performs the pen-to-mouse promotion that legacy
    /// applications such as osu!stable rely on.
    /// </summary>
    public bool ConsumePointerMessages { get; set; } = true;

    public bool Start(int left, int top, int width, int height, Action<IntPtr>? onThreadReady = null)
    {
        _thread = new Thread(() => Run(left, top, width, height, onThreadReady))
        {
            IsBackground = true,
            Name = "PointerEventSink"
        };
        _thread.Start();

        if (!_ready.Wait(TimeSpan.FromSeconds(5)))
            throw new TimeoutException("pointer sink window did not start");

        if (_startupError is not null)
            throw new InvalidOperationException("pointer sink window failed to start", _startupError);

        return _window != IntPtr.Zero;
    }

    private void Run(int left, int top, int width, int height, Action<IntPtr>? onThreadReady)
    {
        try
        {
            _className = "Touchpad2TabletPointerSink_" + Guid.NewGuid().ToString("N");
            _proc = WindowProc;
            var module = GetModuleHandle(null);

            var wc = new WindowClass
            {
                Style = 0,
                Proc = _proc,
                Instance = module,
                Background = (IntPtr)6, // COLOR_WINDOW + 1 stock brush
                Name = _className
            };

            if (RegisterClass(ref wc) == 0)
                throw new InvalidOperationException("RegisterClass failed: " + Marshal.GetLastWin32Error());

            _window = CreateWindowEx(
                WsExTopmost | WsExToolWindow | WsExNoActivate,
                _className, "Touchpad2Tablet pointer sink",
                WsPopup | WsVisible,
                left, top, width, height,
                IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);

            if (_window == IntPtr.Zero)
                throw new InvalidOperationException("CreateWindowEx failed: " + Marshal.GetLastWin32Error());

            ShowWindow(_window, SwShowNoActivate);
            SetWindowPos(_window, new IntPtr(-1), left, top, width, height, 0x0010 | 0x0040); // NOACTIVATE|SHOWWINDOW
        }
        catch (Exception ex)
        {
            _startupError = ex;
            _ready.Set();
            return;
        }

        _ready.Set();

        try
        {
            onThreadReady?.Invoke(_window);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("sink onThreadReady callback failed: " + ex);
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
            if (_window != IntPtr.Zero)
            {
                DestroyWindow(_window);
                _window = IntPtr.Zero;
            }

            UnregisterClass(_className, GetModuleHandle(null));
        }
    }

    private IntPtr WindowProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam)
    {
        switch (message)
        {
            case WmDestroy:
                PostQuitMessage(0);
                return IntPtr.Zero;

            case WmClose:
                return IntPtr.Zero;

            case PointerInterop.WmPointerDown:
            case PointerInterop.WmPointerUp:
            case PointerInterop.WmPointerUpdate:
            case PointerInterop.WmPointerEnter:
            case PointerInterop.WmPointerLeave:
                ReportPointer(message, wParam);
                return ConsumePointerMessages
                    ? IntPtr.Zero
                    : DefWindowProc(window, message, wParam, lParam);

            case WmMouseMove:
            case WmLButtonDown:
            case WmLButtonUp:
                ReportMouse(window, message);
                return IntPtr.Zero;
        }

        return DefWindowProc(window, message, wParam, lParam);
    }

    private void ReportPointer(uint message, UIntPtr wParam)
    {
        var pointerId = (uint)(wParam.ToUInt64() & 0xFFFF);
        if (!PointerInterop.GetPointerInfo(pointerId, out var info))
            return;

        PointerInterop.GetPointerType(pointerId, out var type);
        var hasPressure = false;
        uint pressure = 0;

        if (type == PointerInterop.PointerTypePen
            && PointerInterop.GetPointerPenInfo(pointerId, out var pen)
            && (pen.PenMask & PointerInterop.PenMaskPressure) != 0)
        {
            hasPressure = true;
            pressure = pen.Pressure;
        }

        var name = message switch
        {
            PointerInterop.WmPointerDown => "WM_POINTERDOWN",
            PointerInterop.WmPointerUp => "WM_POINTERUP",
            PointerInterop.WmPointerUpdate => "WM_POINTERUPDATE",
            PointerInterop.WmPointerEnter => "WM_POINTERENTER",
            _ => "WM_POINTERLEAVE"
        };

        Sample?.Invoke(new PointerSample(
            name, type, pointerId, info.PointerFlags,
            info.PixelLocation.X, info.PixelLocation.Y, pressure, hasPressure,
            info.SourceDevice.ToInt64()));
    }

    private void ReportMouse(IntPtr window, uint message)
    {
        var packed = GetMessagePos();
        var x = (short)(packed & 0xFFFF);
        var y = (short)((packed >> 16) & 0xFFFF);
        var name = message switch
        {
            WmLButtonDown => "WM_LBUTTONDOWN",
            WmLButtonUp => "WM_LBUTTONUP",
            _ => "WM_MOUSEMOVE"
        };

        Sample?.Invoke(new PointerSample(name, 0, 0, 0, x, y, 0, false, 0, GetMessageExtraInfo()));
    }

    public void Stop()
    {
        _stop = true;
        if (_window != IntPtr.Zero)
            PostMessage(_window, WmDestroy, UIntPtr.Zero, IntPtr.Zero);

        if (_thread is { } thread && Thread.CurrentThread != thread)
            thread.Join(TimeSpan.FromSeconds(3));

        _thread = null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Stop();
        _ready.Dispose();
    }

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Style;
        public WndProcDelegate Proc;
        public int ClassExtra;
        public int WindowExtra;
        public IntPtr Instance;
        public IntPtr Icon;
        public IntPtr Cursor;
        public IntPtr Background;
        public string? Menu;
        public string Name;
    }

    private delegate IntPtr WndProcDelegate(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClass(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClass(string className, IntPtr instance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        uint exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height,
        IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(
        IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Message message, IntPtr window, uint filterMin, uint filterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Message message);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DispatchMessage(ref Message message);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern void PostQuitMessage(int exitCode);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll")]
    private static extern int GetMessagePos();

    [DllImport("user32.dll")]
    private static extern long GetMessageExtraInfo();
}
