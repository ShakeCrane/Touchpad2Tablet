using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using AsusTouchpad;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.App;

public partial class MainWindow
{
    private const int PauseShortcutId = 0x523;
    private HwndSource? _shortcutSource;
    private bool? _pauseShortcut;
    private int _pauseShortcutError;
    private long _shortcutRetryAfter;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint window, int id);

    private void InitializePauseShortcut()
    {
        if (_shortcutSource != null) return;
        _shortcutSource = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        _shortcutSource?.AddHook(OnWindowMessage);
        UpdatePauseShortcut();
    }

    private void UpdatePauseShortcut()
    {
        if (_shortcutSource == null) return;
        // Keep the recovery key across Alt+Tab and device reconnects, even with no raw input reader.
        if (!_allowExit && !_sessionSuspended && (!TouchpadControl.Enabled || CanPublish))
        {
            if (_pauseShortcut == true || _pauseShortcut == false && !MonotonicClock.IsDue(_shortcutRetryAfter)) return;
            _pauseShortcut = RegisterHotKey(_shortcutSource.Handle, PauseShortcutId, 0x4003, 0x7B);
            _pauseShortcutError = _pauseShortcut == true ? 0 : Marshal.GetLastWin32Error();
            _shortcutRetryAfter = _pauseShortcut == false ? MonotonicClock.Deadline(2000) : 0;
            return;
        }
        if (_pauseShortcut == true) UnregisterHotKey(_shortcutSource.Handle, PauseShortcutId);
        _pauseShortcut = null;
        _pauseShortcutError = 0;
        _shortcutRetryAfter = 0;
    }

    private nint OnWindowMessage(nint window, int message, nint id, nint data, ref bool handled)
    {
        // WM_DEVICECHANGE / DBT_DEVNODES_CHANGED also reaches the hidden tray window.
        if (message == 0x219 && id == 7)
            _checkTopologyAfter = MonotonicClock.Deadline(400);
        if (message == 0x312 && id == PauseShortcutId && _pauseShortcut == true)
        {
            handled = true;
            ToggleEmergencyPause();
            AppLog.Write(TouchpadControl.Enabled ? "hotkey: resumed" : "hotkey: paused");
            UpdateLiveHint();
        }
        return 0;
    }

    private void ResumeMode_Click(object sender, RoutedEventArgs e)
    {
        if (!TouchpadControl.Enabled) ToggleEmergencyPause();
    }

    private void DisposePauseShortcut()
    {
        if (_shortcutSource == null) return;
        if (_pauseShortcut == true) UnregisterHotKey(_shortcutSource.Handle, PauseShortcutId);
        _shortcutSource.RemoveHook(OnWindowMessage);
        _shortcutSource = null;
    }
}
