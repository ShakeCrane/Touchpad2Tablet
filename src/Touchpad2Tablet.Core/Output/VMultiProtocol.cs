namespace Touchpad2Tablet.Core.Output;

/// <summary>
/// Byte-exact VMulti report layout, derived from the report descriptor embedded in the signed
/// vmulti.sys that OTD / HUION / Pentablet packages install:
///
///   05 0D 09 01 A1 01 85 05 09 20 A1 00 09 42 09 32 09 47 09 44 09 45 09 3C
///   15 00 25 01 75 01 95 06 81 02 09 32 75 01 95 01 81 02 81 03
///   05 01 09 30 75 10 95 01 A4 55 0D 65 13 35 00 46 40 1F 26 FF 7F 81 02
///   09 31 46 88 13 26 FF 7F 81 02 B4 05 0D 09 30 26 FF 1F 46 FF 1F 55 00
///   66 11 E1 75 10 81 02 09 3D 09 3E 15 81 25 7F 75 08 95 02 81 02 C0 C0
///
/// Digitizer report (report ID 5): [id][flags][x16][y16][pressure16][tiltX][tiltY] = 10 bytes.
/// Report ID 8 has the same layout with 14-bit coordinates (logical maximum 0x3FFF).
/// The control collection (usage 0xFF00/0x01, report ID 0x40) accepts a 65-byte output report
/// whose payload is forwarded, unchanged, as the next HID input report.
/// </summary>
public static class VMultiProtocol
{
    public const byte ControlReportId = 0x40;
    public const int ControlReportLength = 65;
    public const int ControlHeaderLength = 2;

    public const byte DigitizerReportId = 0x05;
    public const byte DigitizerReportId14Bit = 0x08;
    public const int DigitizerReportLength = 10;

    public const ushort MaxCoordinate16Bit = 0x7FFF;
    public const ushort MaxCoordinate14Bit = 0x3FFF;

    // Bit 0..5 of the digitizer flags byte, in descriptor order.
    public const byte TipSwitch = 0x01;
    public const byte InRange = 0x02;
    public const byte Confidence = 0x04;
    public const byte BarrelSwitch = 0x08;
    public const byte Eraser = 0x10;
    public const byte Invert = 0x20;
    /// <summary>Second In Range declaration (bit 6). Windows reads bit 1, hardware reads both.</summary>
    public const byte InRangeAlt = 0x40;

    public const ushort MaxPressure15Bit = 0x1FFF;
    public const ushort MaxPressure14Bit = 0x3FFF;

    public static byte[] BuildDigitizerReport(
        ushort x, ushort y, byte flags, ushort pressure = 0, sbyte tiltX = 0, sbyte tiltY = 0,
        byte reportId = DigitizerReportId)
    {
        return
        [
            reportId,
            flags,
            (byte)(x & 0xFF),
            (byte)(x >> 8),
            (byte)(y & 0xFF),
            (byte)(y >> 8),
            (byte)(pressure & 0xFF),
            (byte)(pressure >> 8),
            (byte)tiltX,
            (byte)tiltY
        ];
    }

    /// <summary>Wraps an inner HID report in the VMulti 0x40 control report.</summary>
    public static byte[] WrapControlReport(byte[] innerReport)
    {
        if (innerReport.Length > ControlReportLength - ControlHeaderLength)
            throw new ArgumentOutOfRangeException(nameof(innerReport));

        var report = new byte[ControlReportLength];
        report[0] = ControlReportId;
        report[1] = (byte)innerReport.Length;
        innerReport.CopyTo(report, ControlHeaderLength);
        return report;
    }

    // The synchronous writer owns a private 65-byte buffer for the duration of its connection.
    internal static void FillPenReport(byte[] buffer, ushort x, ushort y, bool inRange, bool down,
        ushort pressure, sbyte tiltX, sbyte tiltY, byte id)
    {
        buffer[0] = ControlReportId;
        buffer[1] = DigitizerReportLength;
        buffer[2] = id;
        buffer[3] = inRange ? (byte)(InRange | InRangeAlt | Confidence | (down ? TipSwitch : 0)) : (byte)0;
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(4), x);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(6), y);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(8), pressure);
        buffer[10] = (byte)tiltX;
        buffer[11] = (byte)tiltY;
    }

    public static byte[] BuildPenReport(
        ushort x, ushort y, bool tipDown, ushort pressure = 0,
        sbyte tiltX = 0, sbyte tiltY = 0, byte reportId = DigitizerReportId)
    {
        var flags = (byte)(InRange | InRangeAlt | Confidence);
        if (tipDown)
            flags |= TipSwitch;

        return WrapControlReport(BuildDigitizerReport(x, y, flags, pressure, tiltX, tiltY, reportId));
    }

    public static byte[] BuildPenReleaseReport(
        ushort x, ushort y, byte reportId = DigitizerReportId) =>
        WrapControlReport(BuildDigitizerReport(x, y, 0, 0, 0, 0, reportId));
}
