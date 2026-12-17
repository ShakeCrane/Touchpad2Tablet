using System.Buffers.Binary;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// The 8-byte pen report the virtual tablet emits, byte-compatible with the Waltop 5.8" entry that
/// stock osu!lazer's embedded OpenTabletDriver already ships (parser
/// <c>Parsers.Genius.GeniusReportParserV2</c>):
///
///   [0]        = 0x02  tool-report marker; the parser switches on this byte
///   [1..2]     = X     little endian, 0..10000
///   [3..4]     = Y     little endian, 0..6000
///   [5] bit 0  = In Range      (Windows pen semantics; the OTD parser ignores it)
///   [5] bit 2  = Tip Switch    (the OTD parser reads this bit as "pressure is valid")
///   [5] bits 3..4 = pen side buttons (unused)
///   [6..7]     = Tip Pressure little endian, 0..1023
///
/// A touchpad has no hover and no pressure sensor, so bit 2 doubles as the click signal: the pen
/// presses exactly when the user asked for contact clicks, and pressure is a constant digital value
/// rather than a real measurement.
/// </summary>
public static class TabletPenReport
{
    /// <summary>Length of a complete report in bytes.</summary>
    public const int Length = 8;

    /// <summary>Byte 0 of a tool report, which the OTD parser dispatches on.</summary>
    public const byte ToolReport = 0x02;

    /// <summary>Status bit reporting that the pen is near the surface (always set).</summary>
    public const byte FlagInRange = 0x01;

    /// <summary>Status bit the OTD parser reads as "pressure is valid"; also our click signal.</summary>
    public const byte FlagTip = 0x04;

    /// <summary>Largest X value, the active width in device units.</summary>
    public const ushort MaxX = 10000;

    /// <summary>Largest Y value, the active height in device units.</summary>
    public const ushort MaxY = 6000;

    /// <summary>Largest pressure value the pressure field carries.</summary>
    public const ushort MaxPressure = 1023;

    /// <summary>
    /// Builds one report. Coordinates are clipped to the device ranges the host was told about, and
    /// pressure is clamped to <see cref="MaxPressure"/>; a released tip always reports zero pressure
    /// so applications never see pressure without contact.
    /// </summary>
    public static byte[] Build(
        ushort x, ushort y, bool tipDown, ushort pressure, bool inRange = true)
    {
        var report = new byte[Length];
        Fill(report, x, y, tipDown, pressure, inRange);
        return report;
    }

    internal static void Fill(Span<byte> report, ushort x, ushort y, bool tipDown, ushort pressure, bool inRange)
    {
        report[0] = ToolReport;

        var flags = inRange ? FlagInRange : (byte)0;
        if (tipDown)
            flags |= FlagTip;
        report[5] = flags;

        BinaryPrimitives.WriteUInt16LittleEndian(report.Slice(1), Math.Min(x, MaxX));
        BinaryPrimitives.WriteUInt16LittleEndian(report.Slice(3), Math.Min(y, MaxY));
        BinaryPrimitives.WriteUInt16LittleEndian(
            report.Slice(6), tipDown ? Math.Min(pressure, MaxPressure) : (ushort)0);
    }
}
