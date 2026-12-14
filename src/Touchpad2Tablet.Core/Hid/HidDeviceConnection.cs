using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Core.Hid;

internal interface IHidReportWriter : IDisposable
{
    bool TryWriteReport(byte[] report, out int bytesWritten, out string error);
}

/// <summary>
/// Owns an open HID collection handle. Writes are synchronous and return the exact Win32
/// error instead of silently succeeding, so callers can distinguish "driver accepted the
/// report" from "the report was consumed".
/// </summary>
public sealed class HidDeviceConnection : IHidReportWriter
{
    private IntPtr _handle;
    private bool _disposed;

    private HidDeviceConnection(string devicePath, IntPtr handle)
    {
        DevicePath = devicePath;
        _handle = handle;
    }

    public string DevicePath { get; }

    public static HidDeviceConnection? TryOpen(string devicePath, bool writable)
    {
        var access = writable
            ? HidNative.GenericRead | HidNative.GenericWrite
            : HidNative.GenericRead;

        var handle = HidDeviceEnumerator.Open(devicePath, access);
        if (handle == IntPtr.Zero && writable)
            handle = HidDeviceEnumerator.Open(devicePath, HidNative.GenericWrite);

        return handle == IntPtr.Zero ? null : new HidDeviceConnection(devicePath, handle);
    }

    public bool TryWriteReport(byte[] report, out int bytesWritten, out string error)
    {
        ThrowIfDisposed();
        bytesWritten = 0;
        if (HidNative.WriteFile(_handle, report, (uint)report.Length, out var written, IntPtr.Zero))
        {
            bytesWritten = (int)written;
            error = string.Empty;
            return true;
        }

        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
        return false;
    }

    public bool TrySetFeature(byte[] report, out string error)
    {
        ThrowIfDisposed();
        if (HidNative.HidD_SetFeature(_handle, report, (uint)report.Length))
        {
            error = string.Empty;
            return true;
        }

        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
        return false;
    }

    public bool TryGetFeature(byte[] report, out int bytesRead, out string error)
    {
        ThrowIfDisposed();
        if (HidNative.HidD_GetFeature(_handle, report, (uint)report.Length))
        {
            bytesRead = report.Length;
            error = string.Empty;
            return true;
        }

        bytesRead = 0;
        error = new Win32Exception(Marshal.GetLastWin32Error()).Message;
        return false;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_handle != IntPtr.Zero)
        {
            HidNative.CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
    }
}
