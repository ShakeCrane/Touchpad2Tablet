using System.ComponentModel;
using System.Runtime.InteropServices;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Drives a system "synthetic pen" (POINTER_TYPE.PEN) through CreateSyntheticPointerDevice /
/// InjectSyntheticPointerInput. Windows exposes it through the real pointer input stack, so
/// pen-aware applications receive absolute WM_POINTER pen input instead of mouse deltas, with
/// no kernel driver and no administrator rights.
/// </summary>
public sealed class SyntheticPenDevice : IDisposable
{
    private const int PointerFeedbackDefault = 1;

    private IntPtr _device;
    private bool _inContact;
    private bool _disposed;
    private int _lastX;
    private int _lastY;

    private SyntheticPenDevice(IntPtr device) => _device = device;

    public enum State
    {
        Hover,
        Down,
        Move,
        Up,
        Leave
    }

    /// <summary>Creates a single-contact synthetic pen, or returns null with the Win32 reason.</summary>
    public static SyntheticPenDevice? TryCreate(out string error)
    {
        var device = PointerInterop.CreateSyntheticPointerDevice(
            PointerInterop.PointerTypePen, 1, PointerFeedbackDefault);

        if (device == IntPtr.Zero)
        {
            error = "CreateSyntheticPointerDevice failed: "
                + new Win32Exception(Marshal.GetLastWin32Error()).Message;
            return null;
        }

        error = string.Empty;
        return new SyntheticPenDevice(device);
    }

    /// <summary>Injects one pen sample at an absolute screen pixel position.</summary>
    public bool Inject(int screenX, int screenY, State state, uint pressure, out string error)
    {
        ThrowIfDisposed();

        var flags = state switch
        {
            State.Hover => PointerInterop.FlagInRange | PointerInterop.FlagUpdate | PointerInterop.FlagPrimary,
            State.Down => PointerInterop.FlagInRange | PointerInterop.FlagInContact
                         | PointerInterop.FlagDown | PointerInterop.FlagPrimary,
            State.Move => PointerInterop.FlagInRange | PointerInterop.FlagInContact
                         | PointerInterop.FlagUpdate | PointerInterop.FlagPrimary,
            State.Up => PointerInterop.FlagUp | PointerInterop.FlagUpdate,
            State.Leave => PointerInterop.FlagUpdate,
            _ => PointerInterop.FlagUpdate
        };

        var info = new PointerInterop.PointerTypeInfo
        {
            Type = PointerInterop.PointerTypePen
        };

        info.PenInfo.PointerInfo.PointerType = PointerInterop.PointerTypePen;
        info.PenInfo.PointerInfo.PointerFlags = flags;
        info.PenInfo.PointerInfo.PixelLocation.X = screenX;
        info.PenInfo.PointerInfo.PixelLocation.Y = screenY;
        info.PenInfo.PointerInfo.PixelLocationRaw.X = screenX;
        info.PenInfo.PointerInfo.PixelLocationRaw.Y = screenY;
        info.PenInfo.PointerInfo.HimetricLocation.X = screenX * 254 / 10;
        info.PenInfo.PointerInfo.HimetricLocation.Y = screenY * 254 / 10;
        info.PenInfo.PointerInfo.HimetricLocationRaw.X = screenX * 254 / 10;
        info.PenInfo.PointerInfo.HimetricLocationRaw.Y = screenY * 254 / 10;
        info.PenInfo.PointerInfo.Time = (uint)Environment.TickCount;
        info.PenInfo.PenMask = PointerInterop.PenMaskPressure;
        info.PenInfo.Pressure = pressure;

        if (!PointerInterop.InjectSyntheticPointerInput(_device, new[] { info }, 1))
        {
            error = "InjectSyntheticPointerInput failed: "
                + new Win32Exception(Marshal.GetLastWin32Error()).Message;
            return false;
        }

        _inContact = state is State.Down or State.Move;
        _lastX = screenX;
        _lastY = screenY;
        error = string.Empty;
        return true;
    }

    /// <summary>Best-effort lift so no stuck pen contact survives a shutdown or error path.</summary>
    public void TryRelease()
    {
        if (_disposed || _device == IntPtr.Zero || !_inContact)
            return;

        try
        {
            Inject(_lastX, _lastY, State.Up, 0, out _);
        }
        catch
        {
            // Nothing useful can be done while tearing down.
        }

        _inContact = false;
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed)
            return;

        TryRelease();
        _disposed = true;

        if (_device != IntPtr.Zero)
        {
            PointerInterop.DestroySyntheticPointerDevice(_device);
            _device = IntPtr.Zero;
        }
    }
}
