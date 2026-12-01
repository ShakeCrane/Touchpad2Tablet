using System.Buffers.Binary;
using System.Text;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// The USB/IP 1.1.1 wire format spoken by the Linux stub driver and by the signed
/// vadimgrn/usbip-win2 Windows client: every multi-byte field is big-endian, an operation exchange
/// is an 8-byte header, a URB command is 48 bytes and a URB completion is 40 or 48 bytes.
/// </summary>
public static class UsbIpProtocol
{
    /// <summary>Protocol version stamped into every operation header.</summary>
    public const ushort Version = 0x0111;

    /// <summary>Client request that lists the devices this server exports.</summary>
    public const ushort OpRequestDevList = 0x8005;

    /// <summary>Server reply to <see cref="OpRequestDevList"/>.</summary>
    public const ushort OpReplyDevList = 0x0005;

    /// <summary>Client request that imports one device by busid.</summary>
    public const ushort OpRequestImport = 0x8003;

    /// <summary>Server reply to <see cref="OpRequestImport"/>.</summary>
    public const ushort OpReplyImport = 0x0003;

    /// <summary>URB submission command.</summary>
    public const uint CommandSubmit = 0x00000001;

    /// <summary>URB cancellation command.</summary>
    public const uint CommandUnlink = 0x00000002;

    /// <summary>URB submission completion.</summary>
    public const uint CommandRetSubmit = 0x00000003;

    /// <summary>URB cancellation completion.</summary>
    public const uint CommandRetUnlink = 0x00000004;

    /// <summary>Success status, both for operations and for URBs.</summary>
    public const int StatusOk = 0;

    /// <summary>Operation-level failure, used for an import of an unknown busid.</summary>
    public const int StatusError = 1;

    /// <summary>EPIPE: the endpoint stalled, which is how a USB device rejects a request.</summary>
    public const int StatusPipe = -32;

    /// <summary>ECONNRESET: the URB an unlink named is no longer queued.</summary>
    public const int StatusConnectionReset = -104;

    /// <summary>Busid this server answers to, in the <c>bus-port</c> form USB/IP uses.</summary>
    public const string BusId = "1-1";

    /// <summary>Bus number advertised for the virtual device.</summary>
    public const uint BusNum = 1;

    /// <summary>Device number advertised for the virtual device.</summary>
    public const uint DevNum = 2;

    /// <summary>USB 2.0 full speed, the speed a low-bandwidth pen tablet reports.</summary>
    public const uint SpeedFull = 2;

    /// <summary>Direction field value for host-to-device transfers.</summary>
    public const uint DirectionOut = 0;

    /// <summary>Direction field value for device-to-host transfers.</summary>
    public const uint DirectionIn = 1;

    /// <summary>
    /// Endpoint number of the interrupt IN endpoint: the URB header carries the number and the
    /// direction separately, so the descriptor's 0x81 arrives here as endpoint 1, direction IN.
    /// </summary>
    public const uint InterruptEndpointNumber = 1;

    /// <summary>Reads a big-endian unsigned 16-bit field.</summary>
    public static ushort ReadUInt16(ReadOnlySpan<byte> source) => BinaryPrimitives.ReadUInt16BigEndian(source);

    /// <summary>Reads a big-endian unsigned 32-bit field.</summary>
    public static uint ReadUInt32(ReadOnlySpan<byte> source) => BinaryPrimitives.ReadUInt32BigEndian(source);

    /// <summary>Reads a big-endian signed 32-bit field.</summary>
    public static int ReadInt32(ReadOnlySpan<byte> source) => BinaryPrimitives.ReadInt32BigEndian(source);

    /// <summary>Writes a big-endian unsigned 16-bit field.</summary>
    public static void WriteUInt16(Span<byte> destination, ushort value) =>
        BinaryPrimitives.WriteUInt16BigEndian(destination, value);

    /// <summary>Writes a big-endian unsigned 32-bit field.</summary>
    public static void WriteUInt32(Span<byte> destination, uint value) =>
        BinaryPrimitives.WriteUInt32BigEndian(destination, value);

    /// <summary>Writes a big-endian signed 32-bit field.</summary>
    public static void WriteInt32(Span<byte> destination, int value) =>
        BinaryPrimitives.WriteInt32BigEndian(destination, value);

    /// <summary>
    /// Decodes one of the fixed-width, zero-padded ASCII fields of a
    /// <c>usbip_usb_device</c> structure (<c>path[256]</c>, <c>busid[32]</c>).
    /// </summary>
    public static string ReadFixedAscii(ReadOnlySpan<byte> source)
    {
        var terminator = source.IndexOf((byte)0);
        return Encoding.ASCII.GetString(terminator < 0 ? source : source[..terminator]);
    }

    /// <summary>Encodes a fixed-width, zero-padded ASCII field, rejecting text that would not fit.</summary>
    public static void WriteFixedAscii(Span<byte> destination, string text)
    {
        if (text.Length > destination.Length)
            throw new ArgumentException($"\"{text}\" does not fit in {destination.Length} bytes.", nameof(text));

        destination.Clear();
        Encoding.ASCII.GetBytes(text, destination);
    }
}

/// <summary>
/// The 8-byte operation header that opens every non-URB message: version, command and status.
/// </summary>
public readonly record struct UsbIpOpHeader(ushort Version, ushort Command, uint Status)
{
    /// <summary>Fixed size of an operation header.</summary>
    public const int Size = 8;

    /// <summary>Builds a header carrying this server's protocol version.</summary>
    public static UsbIpOpHeader Create(ushort command, uint status = UsbIpProtocol.StatusOk) =>
        new(UsbIpProtocol.Version, command, status);

    /// <summary>Parses an operation header.</summary>
    public static UsbIpOpHeader Parse(ReadOnlySpan<byte> source) => new(
        UsbIpProtocol.ReadUInt16(source),
        UsbIpProtocol.ReadUInt16(source[2..]),
        UsbIpProtocol.ReadUInt32(source[4..]));

    /// <summary>Serialises the header.</summary>
    public void Write(Span<byte> destination)
    {
        UsbIpProtocol.WriteUInt16(destination, Version);
        UsbIpProtocol.WriteUInt16(destination[2..], Command);
        UsbIpProtocol.WriteUInt32(destination[4..], Status);
    }
}

/// <summary>
/// The 20-byte basic header shared by every URB command and completion: command, sequence number,
/// device id, direction and endpoint.
/// </summary>
public readonly record struct UsbIpUrbHeader(
    uint Command, uint SequenceNumber, uint DeviceId, uint Direction, uint Endpoint)
{
    /// <summary>Fixed size of the basic URB header.</summary>
    public const int Size = 20;

    /// <summary>Parses the basic header.</summary>
    public static UsbIpUrbHeader Parse(ReadOnlySpan<byte> source) => new(
        UsbIpProtocol.ReadUInt32(source),
        UsbIpProtocol.ReadUInt32(source[4..]),
        UsbIpProtocol.ReadUInt32(source[8..]),
        UsbIpProtocol.ReadUInt32(source[12..]),
        UsbIpProtocol.ReadUInt32(source[16..]));

    /// <summary>Serialises the basic header.</summary>
    public void Write(Span<byte> destination)
    {
        UsbIpProtocol.WriteUInt32(destination, Command);
        UsbIpProtocol.WriteUInt32(destination[4..], SequenceNumber);
        UsbIpProtocol.WriteUInt32(destination[8..], DeviceId);
        UsbIpProtocol.WriteUInt32(destination[12..], Direction);
        UsbIpProtocol.WriteUInt32(destination[16..], Endpoint);
    }
}

/// <summary>
/// The 8-byte control setup packet that every control URB carries. Unlike the USB/IP fields these
/// values are little-endian, exactly as USB defines them.
/// </summary>
public readonly record struct UsbSetupPacket(
    byte RequestType, byte Request, ushort Value, ushort Index, ushort Length)
{
    /// <summary>Fixed size of a setup packet.</summary>
    public const int Size = 8;

    /// <summary>Parses a setup packet.</summary>
    public static UsbSetupPacket Parse(ReadOnlySpan<byte> source) => new(
        source[0],
        source[1],
        BinaryPrimitives.ReadUInt16LittleEndian(source[2..]),
        BinaryPrimitives.ReadUInt16LittleEndian(source[4..]),
        BinaryPrimitives.ReadUInt16LittleEndian(source[6..]));

    /// <summary>Serialises the setup packet.</summary>
    public void Write(Span<byte> destination)
    {
        destination[0] = RequestType;
        destination[1] = Request;
        BinaryPrimitives.WriteUInt16LittleEndian(destination[2..], Value);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[4..], Index);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[6..], Length);
    }
}

/// <summary>
/// A <c>USBIP_CMD_SUBMIT</c>: the basic header, the five submit fields and the setup packet, 48
/// bytes in total. A host-to-device payload follows on the stream and is not part of the header.
/// </summary>
public readonly record struct UsbIpSubmitHeader(
    UsbIpUrbHeader Header,
    uint TransferFlags,
    int TransferBufferLength,
    int StartFrame,
    int PacketCount,
    int Interval,
    UsbSetupPacket Setup)
{
    /// <summary>Fixed size of a submit message; an OUT payload is appended to it.</summary>
    public const int Size = UsbIpUrbHeader.Size + 28;

    /// <summary>Parses a submit message.</summary>
    public static UsbIpSubmitHeader Parse(ReadOnlySpan<byte> source) => new(
        UsbIpUrbHeader.Parse(source),
        UsbIpProtocol.ReadUInt32(source[20..]),
        UsbIpProtocol.ReadInt32(source[24..]),
        UsbIpProtocol.ReadInt32(source[28..]),
        UsbIpProtocol.ReadInt32(source[32..]),
        UsbIpProtocol.ReadInt32(source[36..]),
        UsbSetupPacket.Parse(source[40..]));

    /// <summary>Serialises the submit message.</summary>
    public void Write(Span<byte> destination)
    {
        Header.Write(destination);
        UsbIpProtocol.WriteUInt32(destination[20..], TransferFlags);
        UsbIpProtocol.WriteInt32(destination[24..], TransferBufferLength);
        UsbIpProtocol.WriteInt32(destination[28..], StartFrame);
        UsbIpProtocol.WriteInt32(destination[32..], PacketCount);
        UsbIpProtocol.WriteInt32(destination[36..], Interval);
        Setup.Write(destination[40..]);
    }
}

/// <summary>
/// A <c>USBIP_CMD_UNLINK</c>: the basic header, the sequence number of the URB to cancel and 24
/// reserved zero bytes.
/// </summary>
public readonly record struct UsbIpUnlinkHeader(UsbIpUrbHeader Header, uint UnlinkSequenceNumber)
{
    /// <summary>Total size of an unlink message.</summary>
    public const int Size = UsbIpUrbHeader.Size + 28;

    /// <summary>Parses an unlink message.</summary>
    public static UsbIpUnlinkHeader Parse(ReadOnlySpan<byte> source) =>
        new(UsbIpUrbHeader.Parse(source), UsbIpProtocol.ReadUInt32(source[UsbIpUrbHeader.Size..]));

    /// <summary>Serialises the unlink message, including its reserved zero bytes.</summary>
    public void Write(Span<byte> destination)
    {
        Header.Write(destination);
        UsbIpProtocol.WriteUInt32(destination[UsbIpUrbHeader.Size..], UnlinkSequenceNumber);
        destination[(UsbIpUrbHeader.Size + 4)..Size].Clear();
    }
}

/// <summary>
/// A <c>USBIP_RET_SUBMIT</c> header: the basic header plus status, transferred length and the
/// isochronous counters. IN data follows it on the stream.
/// </summary>
public readonly record struct UsbIpRetSubmitHeader(
    UsbIpUrbHeader Header,
    int Status,
    int ActualLength,
    int StartFrame,
    int PacketCount,
    int ErrorCount)
{
    /// <summary>
    /// Fixed size of a submit completion; IN data is appended to it. The protocol documentation lists
    /// only the five fields (20 bytes), but every real implementation transmits the whole 48-byte
    /// union struct with the tail zeroed and clients read a fixed 48 bytes: a 40-byte reply leaves
    /// the client waiting for eight bytes that never arrive.
    /// </summary>
    public const int Size = UsbIpUrbHeader.Size + 28;

    /// <summary>Serialises the completion header, including its zero padding.</summary>
    public void Write(Span<byte> destination)
    {
        Header.Write(destination);
        UsbIpProtocol.WriteInt32(destination[20..], Status);
        UsbIpProtocol.WriteInt32(destination[24..], ActualLength);
        UsbIpProtocol.WriteInt32(destination[28..], StartFrame);
        UsbIpProtocol.WriteInt32(destination[32..], PacketCount);
        UsbIpProtocol.WriteInt32(destination[36..], ErrorCount);
        destination[40..Size].Clear();
    }
}

/// <summary>
/// A <c>USBIP_RET_UNLINK</c>: the basic header, a status and 24 reserved zero bytes.
/// </summary>
public readonly record struct UsbIpRetUnlinkHeader(UsbIpUrbHeader Header, int Status)
{
    /// <summary>Total size of an unlink completion.</summary>
    public const int Size = UsbIpUrbHeader.Size + 28;

    /// <summary>Serialises the completion, including its reserved zero bytes.</summary>
    public void Write(Span<byte> destination)
    {
        Header.Write(destination);
        UsbIpProtocol.WriteInt32(destination[UsbIpUrbHeader.Size..], Status);
        destination[(UsbIpUrbHeader.Size + 4)..Size].Clear();
    }
}

/// <summary>
/// The 312-byte <c>usbip_usb_device</c> structure that DEVLIST and IMPORT replies carry:
/// <c>path[256]</c>, <c>busid[32]</c>, the numeric fields and the USB class bytes.
/// </summary>
public readonly record struct UsbIpDeviceInfo(
    string Path,
    string BusId,
    uint BusNum,
    uint DevNum,
    uint Speed,
    ushort VendorId,
    ushort ProductId,
    ushort DeviceVersion,
    byte DeviceClass,
    byte DeviceSubClass,
    byte DeviceProtocol,
    byte ConfigurationValue,
    byte NumConfigurations,
    byte NumInterfaces)
{
    /// <summary>Total size of the structure.</summary>
    public const int Size = 312;

    /// <summary>Width of the <c>path</c> field.</summary>
    public const int PathLength = 256;

    /// <summary>Width of the <c>busid</c> field.</summary>
    public const int BusIdLength = 32;

    /// <summary>
    /// The single device this server exports: the CTE-440 compatible virtual pen tablet, declared
    /// as a full-speed device with one HID interface.
    /// </summary>
    public static UsbIpDeviceInfo Tablet { get; } = new(
        Path: "/virtual/tablet/1-1",
        BusId: UsbIpProtocol.BusId,
        BusNum: UsbIpProtocol.BusNum,
        DevNum: UsbIpProtocol.DevNum,
        Speed: UsbIpProtocol.SpeedFull,
        VendorId: TabletDescriptors.VendorId,
        ProductId: TabletDescriptors.ProductId,
        DeviceVersion: TabletDescriptors.DeviceVersion,
        DeviceClass: 0,
        DeviceSubClass: 0,
        DeviceProtocol: 0,
        ConfigurationValue: TabletDescriptors.ConfigurationValue,
        NumConfigurations: 1,
        NumInterfaces: 1);

    /// <summary>Parses the structure, which is what a client driver does with a reply.</summary>
    public static UsbIpDeviceInfo Parse(ReadOnlySpan<byte> source)
    {
        if (source.Length < Size)
            throw new ArgumentException($"A usbip_usb_device structure is {Size} bytes.", nameof(source));

        return new UsbIpDeviceInfo(
            Path: UsbIpProtocol.ReadFixedAscii(source[..PathLength]),
            BusId: UsbIpProtocol.ReadFixedAscii(source.Slice(PathLength, BusIdLength)),
            BusNum: UsbIpProtocol.ReadUInt32(source[288..]),
            DevNum: UsbIpProtocol.ReadUInt32(source[292..]),
            Speed: UsbIpProtocol.ReadUInt32(source[296..]),
            VendorId: UsbIpProtocol.ReadUInt16(source[300..]),
            ProductId: UsbIpProtocol.ReadUInt16(source[302..]),
            DeviceVersion: UsbIpProtocol.ReadUInt16(source[304..]),
            DeviceClass: source[306],
            DeviceSubClass: source[307],
            DeviceProtocol: source[308],
            ConfigurationValue: source[309],
            NumConfigurations: source[310],
            NumInterfaces: source[311]);
    }

    /// <summary>Serialises the structure into a 312-byte network-order block.</summary>
    public void Write(Span<byte> destination)
    {
        if (destination.Length < Size)
            throw new ArgumentException($"A usbip_usb_device structure is {Size} bytes.", nameof(destination));

        destination[..Size].Clear();
        UsbIpProtocol.WriteFixedAscii(destination[..PathLength], Path);
        UsbIpProtocol.WriteFixedAscii(destination.Slice(PathLength, BusIdLength), BusId);
        UsbIpProtocol.WriteUInt32(destination[288..], BusNum);
        UsbIpProtocol.WriteUInt32(destination[292..], DevNum);
        UsbIpProtocol.WriteUInt32(destination[296..], Speed);
        UsbIpProtocol.WriteUInt16(destination[300..], VendorId);
        UsbIpProtocol.WriteUInt16(destination[302..], ProductId);
        UsbIpProtocol.WriteUInt16(destination[304..], DeviceVersion);
        destination[306] = DeviceClass;
        destination[307] = DeviceSubClass;
        destination[308] = DeviceProtocol;
        destination[309] = ConfigurationValue;
        destination[310] = NumConfigurations;
        destination[311] = NumInterfaces;
    }
}
