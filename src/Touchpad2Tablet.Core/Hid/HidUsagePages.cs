namespace Touchpad2Tablet.Core.Hid;

/// <summary>HID usage pages/usages used for device identification (no vendor ids are hard-coded).</summary>
public static class HidUsagePages
{
    public const ushort GenericDesktop = 0x01;
    public const ushort Mouse = 0x02;
    public const ushort Digitizer = 0x0D;
    public const ushort VendorDefined = 0xFF00;
    public const ushort Button = 0x09;
    public const ushort Consumer = 0x0C;

    public const ushort DigitizerPen = 0x02;
    public const ushort DigitizerTouchScreen = 0x04;
    public const ushort DigitizerTouchPad = 0x05;
    public const ushort DigitizerConfiguration = 0x0E;
}
