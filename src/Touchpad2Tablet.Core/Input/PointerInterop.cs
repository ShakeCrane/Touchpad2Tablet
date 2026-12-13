using System.Runtime.InteropServices;

namespace Touchpad2Tablet.Core.Input;

/// <summary>Shared Win32 pointer structures/flags so injection and verification agree byte for byte.</summary>
public static class PointerInterop
{
    // POINTER_INPUT_TYPE (used by GetPointerType / WM_POINTER messages)
    public const int PointerTypePointer = 1;
    public const int PointerTypeTouch = 2;
    public const int PointerTypePen = 3;
    public const int PointerTypeMouse = 4;
    public const int PointerTypeTouchPad = 5;

    // POINTER_DEVICE_TYPE (used by GetPointerDevices) — note the different numbering.
    public const int DeviceTypeIntegratedPen = 1;
    public const int DeviceTypeExternalPen = 2;
    public const int DeviceTypeTouch = 3;
    public const int DeviceTypeTouchPad = 4;

    public static string InputTypeName(int type) => type switch
    {
        PointerTypePointer => "POINTER",
        PointerTypeTouch => "TOUCH",
        PointerTypePen => "PEN",
        PointerTypeMouse => "MOUSE",
        PointerTypeTouchPad => "TOUCHPAD",
        _ => $"input{type}"
    };

    public static string DeviceTypeName(int type) => type switch
    {
        DeviceTypeIntegratedPen => "INTEGRATED_PEN",
        DeviceTypeExternalPen => "EXTERNAL_PEN",
        DeviceTypeTouch => "TOUCH",
        DeviceTypeTouchPad => "TOUCH_PAD",
        _ => $"device{type}"
    };

    // POINTER_FLAGS
    public const uint FlagNew = 0x00000001;
    public const uint FlagInRange = 0x00000002;
    public const uint FlagInContact = 0x00000004;
    public const uint FlagFirstButton = 0x00000010;
    public const uint FlagPrimary = 0x00002000;
    public const uint FlagConfidence = 0x00004000;
    public const uint FlagCanceled = 0x00008000;
    public const uint FlagDown = 0x00010000;
    public const uint FlagUpdate = 0x00020000;
    public const uint FlagUp = 0x00040000;

    // PEN_MASK
    public const uint PenMaskPressure = 0x0001;
    public const uint PenMaskRotation = 0x0002;
    public const uint PenMaskTiltX = 0x0004;
    public const uint PenMaskTiltY = 0x0008;

    // POINTER_MESSAGE_FLAG
    public const uint MessageFlagNew = 0x00000001;
    public const uint MessageFlagInRange = 0x00000002;
    public const uint MessageFlagInContact = 0x00000004;
    public const uint MessageFlagFirstButton = 0x00000010;
    public const uint MessageFlagPrimary = 0x00002000;
    public const uint MessageFlagConfidence = 0x00004000;
    public const uint MessageFlagCanceled = 0x00008000;
    public const uint MessageFlagDown = 0x00010000;
    public const uint MessageFlagUpdate = 0x00020000;
    public const uint MessageFlagUp = 0x00040000;

    // Pointer messages
    public const uint WmPointerUpdate = 0x0245;
    public const uint WmPointerDown = 0x0246;
    public const uint WmPointerUp = 0x0247;
    public const uint WmPointerEnter = 0x0249;
    public const uint WmPointerLeave = 0x024A;
    public const uint WmPointerActivate = 0x024B;
    public const uint WmPointerCaptureChanged = 0x024C;

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PointerInfo
    {
        public int PointerType;
        public uint PointerId;
        public uint FrameId;
        public uint PointerFlags;
        public IntPtr SourceDevice;
        public IntPtr TargetWindow;
        public Point PixelLocation;
        public Point HimetricLocation;
        public Point PixelLocationRaw;
        public Point HimetricLocationRaw;
        public uint Time;
        public uint HistoryCount;
        public int InputState;
        public uint KeyStates;
        public ulong PerformanceCount;
        public int ButtonChangeType;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PointerPenInfo
    {
        public PointerInfo PointerInfo;
        public uint PenFlags;
        public uint PenMask;
        public uint Pressure;
        public uint Rotation;
        public int TiltX;
        public int TiltY;
    }

    [StructLayout(LayoutKind.Sequential, Size = 152)]
    public struct PointerTypeInfo
    {
        public int Type;
        public PointerPenInfo PenInfo;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct PointerDeviceInfo
    {
        public uint DisplayOrientation;
        public IntPtr Device;
        public int PointerDeviceType;
        public IntPtr Monitor;
        public uint StartingCursorId;
        public ushort MaxActiveContacts;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 520)]
        public string ProductString;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPointerInfo(uint pointerId, out PointerInfo pointerInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPointerPenInfo(uint pointerId, out PointerPenInfo penInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPointerType(uint pointerId, out int pointerType);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetPointerDevices(ref uint deviceCount, IntPtr pointerDevices);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool EnableMouseInPointer([MarshalAs(UnmanagedType.Bool)] bool enable);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr CreateSyntheticPointerDevice(int pointerType, uint maxCount, int mode);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool InjectSyntheticPointerInput(
        IntPtr device, [In] PointerTypeInfo[] pointerInfo, uint count);

    [DllImport("user32.dll")]
    public static extern void DestroySyntheticPointerDevice(IntPtr device);

    [DllImport("user32.dll")]
    public static extern uint GetMessageExtraInfo();

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    /// <summary>
    /// DPI of the display the window is on, or 96 when the call fails.
    ///
    /// <see cref="SystemDpi"/> returns the DPI of the display where the session logged in and never changes, so a log
    /// written from a 200% second monitor claimed 96 - the exact case that line exists to diagnose.
    /// </summary>
    public static uint WindowDpi(IntPtr window)
    {
        if (window == IntPtr.Zero)
            return SystemDpi();

        try
        {
            return GetDpiForWindow(window);
        }
        catch
        {
            return SystemDpi();
        }
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    /// <summary>
    /// DPI of the login display, or 96 when the call is unavailable. Logged at startup together with the
    /// virtual screen so a user report immediately shows whether the process is DPI-virtualised: an
    /// unaware process sees 1536x960 on a 3072x1920 200% display, an aware one sees 3072x1920.
    /// </summary>
    public static uint SystemDpi()
    {
        try
        {
            return GetDpiForSystem();
        }
        catch
        {
            return 96;
        }
    }

    /// <summary>How long a screen-metrics read may be reused. Displays change rarely.</summary>
    private const long VirtualScreenCacheMilliseconds = 1000;

    private static long _virtualScreenStamp;
    private static (int X, int Y, int Width, int Height) _virtualScreenCache;

    /// <summary>
    /// Virtual desktop bounds in physical pixels, the space WM_POINTER/ptPixelLocation uses. Cached for a
    /// second: this is called once per pen frame, and four GetSystemMetrics calls per frame are four
    /// system calls that only change when a display does.
    /// </summary>
    public static (int X, int Y, int Width, int Height) VirtualScreen()
    {
        var now = Environment.TickCount64;
        if (now - _virtualScreenStamp < VirtualScreenCacheMilliseconds && _virtualScreenStamp != 0)
            return _virtualScreenCache;

        var value = (
            GetSystemMetrics(SmXVirtualScreen),
            GetSystemMetrics(SmYVirtualScreen),
            GetSystemMetrics(SmCxVirtualScreen),
            GetSystemMetrics(SmCyVirtualScreen));

        _virtualScreenCache = value;
        _virtualScreenStamp = now;
        return value;
    }

    /// <summary>Drops the cached screen bounds, e.g. after a display was plugged, unplugged or moved.</summary>
    public static void InvalidateVirtualScreenCache() => _virtualScreenStamp = 0;

    /// <summary>Human readable form of a POINTER_FLAGS value, used by the diagnostics tool.</summary>
    public static string DescribeFlags(uint flags)
    {
        var parts = new List<string>();
        if ((flags & FlagNew) != 0) parts.Add("NEW");
        if ((flags & FlagInRange) != 0) parts.Add("INRANGE");
        if ((flags & FlagInContact) != 0) parts.Add("INCONTACT");
        if ((flags & FlagDown) != 0) parts.Add("DOWN");
        if ((flags & FlagUpdate) != 0) parts.Add("UPDATE");
        if ((flags & FlagUp) != 0) parts.Add("UP");
        if ((flags & FlagPrimary) != 0) parts.Add("PRIMARY");
        if ((flags & FlagConfidence) != 0) parts.Add("CONFIDENCE");
        if ((flags & FlagCanceled) != 0) parts.Add("CANCELED");
        return string.Join("|", parts);
    }

}
