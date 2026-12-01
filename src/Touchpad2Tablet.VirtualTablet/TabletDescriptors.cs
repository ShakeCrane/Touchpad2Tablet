using System.Collections.Immutable;
using System.Text;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// Every byte the virtual tablet hands to the host: a full-speed USB HID device with one interrupt
/// IN endpoint and a single 9-byte Graphire pen report. The identity is the Wacom CTE-440 config
/// that ships inside OpenTabletDriver 0.6.7.0, so a stock osu!lazer already knows how to read it.
/// </summary>
public static class TabletDescriptors
{
    /// <summary>
    /// Compatibility identity borrowed from the Wacom CTE-440 configuration that stock
    /// osu!lazer's embedded OpenTabletDriver 0.6.7.0 already ships: that driver matches on this
    /// vendor/product pair and decodes the 9-byte Graphire report this server emits. It is an
    /// identity only — the product string says virtual device and no Wacom software is involved.
    /// </summary>
    public const ushort VendorId = 0x056A;

    /// <summary>CTE-440 product id, see <see cref="VendorId"/> for why this pair is reused.</summary>
    public const ushort ProductId = 0x0015;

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
        0x6A, 0x05,             // idVendor 0x056A
        0x15, 0x00,             // idProduct 0x0015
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
    /// The HID report descriptor: a Pen application collection, report ID 2, eight data bytes of
    /// status bits, X, Y, tip pressure and auxiliary buttons.
    /// </summary>
    public static ImmutableArray<byte> ReportDescriptor { get; } =
    [
        0x05, 0x0D,             // Usage Page (Digitizers)
        0x09, 0x02,             // Usage (Pen)
        0xA1, 0x01,             // Collection (Application)
        0x85, GraphireReport.ReportId, // Report ID (2): the OTD Graphire parser dispatches on it
        0x09, 0x20,             // Usage (Stylus)
        0xA1, 0x00,             // Collection (Physical)

        0x05, 0x0D,             //   Usage Page (Digitizers)
        0x09, 0x42,             //   Usage (Tip Switch):    byte 1 bit 0
        0x09, 0x32,             //   Usage (In Range):      byte 1 bit 1
        0x09, 0x44,             //   Usage (Barrel Switch): byte 1 bit 2
        0x09, 0x45,             //   Usage (Eraser):        byte 1 bit 3
        0x09, 0x3C,             //   Usage (Invert):        byte 1 bit 4
        0x15, 0x00,             //   Logical Minimum (0)
        0x25, 0x01,             //   Logical Maximum (1)
        0x75, 0x01,             //   Report Size (1)
        0x95, 0x05,             //   Report Count (5)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)
        0x75, 0x03,             //   Report Size (3)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x03,             //   Input (Constant): byte 1 bits 5..7 stay zero

        0x05, 0x01,             //   Usage Page (Generic Desktop)
        0x09, 0x30,             //   Usage (X)
        0x15, 0x00,             //   Logical Minimum (0)
        0x26, 0xE0, 0x27,       //   Logical Maximum (10208): the CTE-440 active width
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)

        0x09, 0x31,             //   Usage (Y)
        0x26, 0x00, 0x1D,       //   Logical Maximum (7424): the CTE-440 active height
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)

        0x05, 0x0D,             //   Usage Page (Digitizers)
        0x09, 0x30,             //   Usage (Tip Pressure)
        0x26, 0xFF, 0x01,       //   Logical Maximum (511): the CTE-440 pressure range
        0x75, 0x10,             //   Report Size (16)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)

        0x75, 0x06,             //   Report Size (6)
        0x95, 0x01,             //   Report Count (1)
        0x81, 0x03,             //   Input (Constant): byte 8 bits 0..5 are padding
        0x09, 0x5A,             //   Usage (0x5A): auxiliary button 1, byte 8 bit 6
        0x09, 0x5B,             //   Usage (0x5B): auxiliary button 2, byte 8 bit 7
        0x15, 0x00,             //   Logical Minimum (0)
        0x25, 0x01,             //   Logical Maximum (1)
        0x75, 0x01,             //   Report Size (1)
        0x95, 0x02,             //   Report Count (2)
        0x81, 0x02,             //   Input (Data, Variable, Absolute)

        0xC0,                   // End Collection (Physical)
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
        BuildStringDescriptor("Touchpad2Tablet Virtual Tablet (CTE-440 compatible)");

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
