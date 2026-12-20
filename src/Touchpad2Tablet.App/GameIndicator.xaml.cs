using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Forms = System.Windows.Forms;
using Brushes = System.Windows.Media.Brushes;
using Rectangle = System.Drawing.Rectangle;
using Point = System.Drawing.Point;

namespace Touchpad2Tablet.App;

internal partial class GameIndicator : Window
{
    private readonly Action _open;
    private readonly Action<double, double> _remember;
    private IntPtr _handle;
    private Rectangle _bounds;
    private Point _press, _origin;
    private bool _drag;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetStyle(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetStyle(nint hwnd, int index, nint value);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);

    public GameIndicator(Action open, Action<double, double> remember)
    {
        InitializeComponent();
        _open = open;
        _remember = remember;
        _handle = new WindowInteropHelper(this).EnsureHandle();
        // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW. Only a deliberate click opens the settings window.
        SetStyle(_handle, -20, GetStyle(_handle, -20) | 0x08000080);
        MouseLeftButtonDown += (_, e) =>
        {
            _press = Forms.Cursor.Position;
            _origin = Position;
            _drag = false;
            CaptureMouse();
            e.Handled = true;
        };
        MouseMove += (_, e) =>
        {
            if (!IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var p = Forms.Cursor.Position;
            var dx = p.X - _press.X;
            var dy = p.Y - _press.Y;
            if (!_drag && Math.Abs(dx) + Math.Abs(dy) < 5 * Scale) return;
            _drag = true;
            Move(_origin.X + dx, _origin.Y + dy);
        };
        MouseLeftButtonUp += (_, e) =>
        {
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            e.Handled = true;
            if (!_drag) { _open(); return; }
            var pos = Position;
            _remember((pos.X - _bounds.Left) / (double)TravelX, (pos.Y - _bounds.Top) / (double)TravelY);
        };
    }

    private double Scale => System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
    private int TravelX => Math.Max(1, _bounds.Width - (int)Math.Ceiling(Width * Scale));
    private int TravelY => Math.Max(1, _bounds.Height - (int)Math.Ceiling(Height * Scale));
    private Point Position
    {
        get
        {
            var p = PointToScreen(new System.Windows.Point());
            return new Point((int)Math.Round(p.X), (int)Math.Round(p.Y));
        }
    }

    private void Move(int x, int y) => SetWindowPos(_handle, 0,
        Math.Clamp(x, _bounds.Left, _bounds.Left + TravelX),
        Math.Clamp(y, _bounds.Top, _bounds.Top + TravelY), 0, 0, 0x15); // no resize, reorder or activation

    public void Present(nint game, double x, double y, bool paused, bool pen, bool tablet, bool? hotkey)
    {
        var connected = hotkey.HasValue && (pen || tablet);
        StateLabel.Text = paused ? L10n.T("暂停") : !connected ? L10n.T("等待") : tablet ? L10n.T("数位板") : L10n.T("虚拟笔");
        Dot.Fill = paused ? Brushes.LightGray : connected ? Brushes.MediumSpringGreen : Brushes.Gold;
        KeyLabel.Text = hotkey switch { true => "Ctrl+Alt+F12", false => L10n.T("快捷键重试中"), _ => L10n.T("点击查看") };
        var bounds = Forms.Screen.FromHandle(game).Bounds;
        if (IsMouseCaptured || (IsVisible && _bounds == bounds)) return;
        _bounds = bounds;
        void Place() => Move(bounds.Left + (int)Math.Round(TravelX * Math.Clamp(x, 0, 1)),
            bounds.Top + (int)Math.Round(TravelY * Math.Clamp(y, 0, 1)));
        Place();
        if (!IsVisible) Show();
        Place(); // showing on a different DPI screen can change the size
    }
}
