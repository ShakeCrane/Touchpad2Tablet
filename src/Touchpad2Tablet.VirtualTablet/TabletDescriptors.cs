using System.Collections.Immutable;
using System.Text;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// Every byte the virtual tablet hands to the host: a full-speed USB HID device with one interrupt
/// IN endpoint and a single 8-byte pen report. The identity is the Waltop Slim Tablet 5.8" entry that
/// ships inside OpenTabletDriver, so a stock osu!lazer already knows how to read it. Waltop is a
/// defunct OEM, which makes this the least harmful identity a stock lazer will accept.
/// </summary>
public static class TabletDescriptors
{
    /// <summary>
    /// Compatibility identity borrowed from the Waltop Slim Tablet 5.8" configuration that stock
    /// osu!lazer's embedded OpenTabletDriver already ships: that driver matches on this
    /// vendor/product pair and decodes the 8-byte report this server emits. Waltop International is
    /// defunct (its devices were only ever rebranded by Genius/Trust/Silvercrest), so no active
    /// product line is being imitated. The product string says virtual device.
    /// </summary>
    public const ushort VendorId = 0x172F;

    /// <summary>Waltop Slim Tablet 5.8" product id, see <see cref="VendorId"/>.</summary>
    public const ushort ProductId = 0x0032;

    /// <summary>Device release number, 1.00.</summary>
    public const ushort DeviceVersion = 0x0100;

    /// <summary>The only configuration this device offers.</summary>
    public const byte ConfigurationValue = 1;

    /// <summary>The only interface this device offers.</summary>
    public const byte InterfaceNumber = 0;

    /// <summary>Address of the interrupt IN endpoint the tablet reports through.</summary>
    public const byte InterruptInEndpoint = 0x81;

    /// <summary>Largest interrupt IN packet, which is also the largest report any host asks for.</summary>
    public const ushort InterruptInMaxPacketSize = 64;

    /// <summary>Polling interval of the interrupt IN endpoint, in frames.</summary>
    public const byte InterruptInInterval = 1;

    /// <summary>Integer of the interface class "HID".</summary>
    public const byte InterfaceClassHid = 3;

    /// <summary>Descriptor type of a device descriptor.</summary>
    public const byte DescriptorTypeDevice = 0x01;

    /// <summary>Descriptor type of a configuration descriptor.</summary>
    public const byte DescriptorTypeConfiguration = 0x02;

    /// <summary>Descriptor type of a string descriptor.</summary>
    public const byte DescriptorTypeString = 0x03;

    /// <summary>Descriptor type of an interface descriptor.</summary>
    public const byte DescriptorTypeInterface = 0x04;

    /// <summary>Descriptor type of an endpoint descriptor.</summary>
    public const byte DescriptorTypeEndpoint = 0x05;

    /// <summary>Descriptor type of a HID descriptor.</summary>
    public const byte DescriptorTypeHid = 0x21;

    /// <summary>Descriptor type of a HID report descriptor.</summary>
    public const byte DescriptorTypeHidReport = 0x22;

    /// <summary>
    /// The 18-byte device descriptor: USB 2.0, class defined per interface, 64-byte control
    /// packets, the CTE-440 identity, three strings and one configuration.
    /// </summary>
    public static ImmutableArray<byte> DeviceDescriptor { get; } =
    [
        0x12,                   // bLength
        DescriptorTypeDevice,   // bDescriptorType
        0x00, 0x02,             // bcdUSB 2.00
        0x00,                   // bDeviceClass: per interface
        0x00,                   // bDeviceSubClass
        0x00,                   // bDeviceProtocol
        0x40,                   // bMaxPacketSize0: 64 bytes
        0x2F, 0x17,             // idVendor 0x172F
        0x32, 0x00,             // idProduct 0x0032
        0x00, 0x01,             // bcdDevice 1.00
        0x01,                   // iManufacturer
        0x02,                   // iProduct
        0x03,                   // iSerialNumber
        0x01                    // bNumConfigurations
    ];

    /// <summary>
    /// The 9-byte HID descriptor, declaring the report descriptor length so hosts can size their
    /// first request for it.
    /// </summary>
    public static ImmutableArray<byte> HidDescriptor { get; }

    /// <summary>
    /// The 34-byte configuration: one HID interface with the interrupt IN endpoint the tablet
    /// reports through.
    /// </summary>
    public static ImmutableArray<byte> ConfigurationDescriptor { get; }

    /// <summary>
    /// The HID report descriptor: one Pen application collection with report ID 2 carrying X, Y, a
    /// status byte (In Range, Tip Switch, two side buttons) and 16-bit tip pressure. Including the
    /// report ID a report is exactly 8 bytes, which is the length the Waltop configuration expects
    /// from the host and which makes byte 0 read 0x02 for the parser, exactly like the real device.
    /// There is no feature report: the three feature initialisation writes the configuration sends
    /// fail harmlessly and OpenTabletDriver only logs them.
    /// </summary>
    public static ImmutableArray<byte> ReportDescriptor { get; } =
    [
        0x05, 0x0D,             // Usage Page (Digitizers)
        0x09, 0x01,             // Usage (Digitizer). Do NOT change this to Pen (0x02): OpenTabletDriver, which
                        // osu!lazer uses to detect tablets, refuses to open devices whose top-level usage
                        // is Pen/TouchScreen/TouchPad (its HID layer keeps a restricted list), and Windows
                        // would also attach its own pen gestures. Generic Digitizer is what makes the
                        // device both visible to the game and free of the OS pen stack.
        0xA1, 0x01,             // Collection (Application)

        0x85, 0x02,             //   Report ID (2): byte 0 of every report; the parser reads it as 0x02

        0x05, 0x01,             //   Usage Page (Generic Desktop)
        0x09, 0x30,             //   Usage (X)
        0x15, 0x00,             //   Logical Minimum (0)
        0x26, 0x10, 0x27,       //   Logical Maximum (10000): the Waltop active width
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute): bytes 1..2

        0x09, 0x31,             //   Usage (Y)
        0x26, 0x70, 0x17,       //   Logical Maximum (6000): the Waltop active height
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute): bytes 3..4

        0x05, 0x0D,             //   Usage Page (Digitizers)
        0x09, 0x32,             //   Usage (In Range):      byte 5 bit 0
        0x15, 0x00,             //   Logical Minimum (0)
        0x25, 0x01,             //   Logical Maximum (1)
        0x75, 0x01,             //   Report Size (1)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)
        0x75, 0x01,             //   Report Size (1)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x03,             //   Input (Constant): byte 5 bit 1 is padding
        0x09, 0x42,             //   Usage (Tip Switch):    byte 5 bit 2, the click signal
        0x09, 0x44,             //   Usage (Barrel Switch): byte 5 bit 3
        0x09, 0x45,             //   Usage (Eraser):        byte 5 bit 4
        0x15, 0x00,             //   Logical Minimum (0)
        0x25, 0x01,             //   Logical Maximum (1)
        0x75, 0x01,             //   Report Size (1)
        0x95, 0x03,             //   Report Count (3)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)
        0x75, 0x03,             //   Report Size (3)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x03,             //   Input (Constant): byte 5 bits 5..7 are padding

        0x05, 0x0D,             //   Usage Page (Digitizers)
        0x09, 0x30,             //   Usage (Tip Pressure)
        0x26, 0xFF, 0x03,       //   Logical Maximum (1023)
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute): bytes 6..7

        // Note: a vendor feature report was tried here so OpenTabletDriver's FeatureInitReport
        // ("Failed to set device feature" in the game log) would stop failing. The host kept reporting
        // MaxFeatureReportLength == 0 for the attached device, i.e. the feature report never reached it, so the
        // declaration was reverted rather than left in the descriptor unverified. The failure itself is only a
        // warning in OTD and does not affect detection or input.
        0xC0                    // End Collection (Application)
    ];
    /// <summary>The en-US language descriptor behind string index 0.</summary>
    public static ImmutableArray<byte> LanguageDescriptor { get; } = [0x04, DescriptorTypeString, 0x09, 0x04];

    /// <summary>String index 1: the manufacturer.</summary>
    public static ImmutableArray<byte> ManufacturerString { get; } = BuildStringDescriptor("Touchpad2Tablet");

    /// <summary>
    /// String index 2: the product. It names the emulated family for the driver that matches on it
    /// and states that the device is virtual, so it is never mistaken for a Wacom product.
    /// </summary>
    public static ImmutableArray<byte> ProductString { get; } =
        BuildStringDescriptor("Touchpad2Tablet Virtual Tablet");

    /// <summary>String index 3: a stable serial number for this virtual device.</summary>
    public static ImmutableArray<byte> SerialString { get; } = BuildStringDescriptor("T2T-0001");

    static TabletDescriptors()
    {
        HidDescriptor =
        [
            0x09,                   // bLength
            DescriptorTypeHid,      // bDescriptorType
            0x11, 0x01,             // bcdHID 1.11
            0x00,                   // bCountryCode
            0x01,                   // bNumDescriptors
            DescriptorTypeHidReport,// bDescriptorType: report
            (byte)(ReportDescriptor.Length & 0xFF),
            (byte)(ReportDescriptor.Length >> 8)
        ];

        ConfigurationDescriptor =
        [
            0x09,                       // bLength
            DescriptorTypeConfiguration,// bDescriptorType
            0x22, 0x00,                 // wTotalLength: 34 bytes
            0x01,                       // bNumInterfaces
            ConfigurationValue,         // bConfigurationValue
            0x00,                       // iConfiguration
            0x80,                       // bmAttributes: bus powered
            0x32,                       // bMaxPower: 100 mA

            0x09,                       // bLength
            DescriptorTypeInterface,    // bDescriptorType
            InterfaceNumber,            // bInterfaceNumber
            0x00,                       // bAlternateSetting
            0x01,                       // bNumEndpoints
            InterfaceClassHid,          // bInterfaceClass
            0x00,                       // bInterfaceSubClass: none, so no boot protocol
            0x00,                       // bInterfaceProtocol
            0x00,                       // iInterface
            .. HidDescriptor,

            0x07,                       // bLength
            DescriptorTypeEndpoint,     // bDescriptorType
            InterruptInEndpoint,        // bEndpointAddress
            0x03,                       // bmAttributes: interrupt
            0x40, 0x00,                 // wMaxPacketSize: 64 bytes
            InterruptInInterval         // bInterval: 1 ms
        ];
    }

    /// <summary>
    /// Returns the descriptor of the given string index, or an empty array for an index this
    /// device does not have.
    /// </summary>
    public static ImmutableArray<byte> GetStringDescriptor(byte index) => index switch
    {
        0 => LanguageDescriptor,
        1 => ManufacturerString,
        2 => ProductString,
        3 => SerialString,
        _ => ImmutableArray<byte>.Empty
    };

    private static ImmutableArray<byte> BuildStringDescriptor(string text)
    {
        var descriptor = new byte[2 + (text.Length * 2)];
        descriptor[0] = (byte)descriptor.Length;
        descriptor[1] = DescriptorTypeString;
        Encoding.Unicode.GetBytes(text, descriptor.AsSpan(2));
        return [.. descriptor];
    }
}
