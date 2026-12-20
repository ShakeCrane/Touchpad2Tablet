using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.App;

/// <summary>
/// Event-driven foreground application monitor. It uses WinEvent notifications
/// rather than polling, so the background app is idle when the foreground window is unchanged.
/// </summary>
internal sealed class ForegroundApplicationMonitor : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;

    private readonly Action<ForegroundApplication?, bool> _onChanged;
    private readonly WinEventDelegate _callback;
    private IntPtr _hook;
    private bool _disposed;

    public ForegroundApplicationMonitor(Action<ForegroundApplication?, bool> onChanged)
    {
        _onChanged = onChanged;
        _callback = HandleForegroundEvent;
        _hook = SetWinEventHook(
            EventSystemForeground,
            EventSystemForeground,
            IntPtr.Zero,
            _callback,
            0,
            0,
            WinEventOutOfContext);

        if (_hook == IntPtr.Zero)
            throw new Win32Exception(Marshal.GetLastWin32Error(), L10n.T("无法注册 Windows 前台窗口事件监听。"));

        PublishCurrent();
    }

    private void HandleForegroundEvent(
        IntPtr hook,
        uint eventType,
        IntPtr window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        PublishCurrent();
    }

    private void PublishCurrent()
    {
        if (_disposed)
            return;

        try
        {
            var application = ForegroundApplicationDetector.GetCurrent(out var isOwnProcess);
            _onChanged(application, isOwnProcess);
        }
        catch
        {
            // A foreground event must never escape into the unmanaged callback boundary.
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_hook != IntPtr.Zero)
        {
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }

        GC.KeepAlive(_callback);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate void WinEventDelegate(
        IntPtr hook,
        uint eventType,
        IntPtr window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWinEventHook(
        uint eventMin,
        uint eventMax,
        IntPtr module,
        WinEventDelegate callback,
        uint processId,
        uint threadId,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWinEvent(IntPtr hook);
}
