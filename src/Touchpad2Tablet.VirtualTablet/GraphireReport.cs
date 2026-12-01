using System.Buffers.Binary;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// The 9-byte Graphire-compatible pen report that the CTE-440 parser in OpenTabletDriver 0.6.7.0
/// consumes: <c>[id][status][x16][y16][pressure16][aux]</c>, little-endian, report ID 2.
/// The status byte carries the tip bit and the proximity bit the Wacom parser expects.
/// </summary>
public static class GraphireReport
{
    /// <summary>Length of a complete report including the report id byte.</summary>
    public const int Length = 9;

    /// <summary>Report id the Graphire parser dispatches on.</summary>
    public const byte ReportId = 0x02;

    /// <summary>Status bit set while the pen tip touches the surface.</summary>
    public const byte TipSwitch = 0x01;

    /// <summary>Status bit the parser reads as "the pen is near the surface".</summary>
    public const byte NearProximity = 0x80;

    /// <summary>Largest X value, the active width of a CTE-440 in device units.</summary>
    public const ushort MaxX = 10208;

    /// <summary>Largest Y value, the active height of a CTE-440 in device units.</summary>
    public const ushort MaxY = 7424;

    /// <summary>Largest pressure value the pressure field carries.</summary>
    public const ushort MaxPressure = 511;

    /// <summary>
    /// Builds one report. Coordinates are device units clipped by the host's capability range, and
    /// pressure is clamped to <see cref="MaxPressure"/> because only ten bits are decoded.
    /// </summary>
    public static byte[] Build(
        ushort x, ushort y, bool tipDown, ushort pressure, bool nearProximity = true)
    {
        var report = new byte[Length];
        report[0] = ReportId;

        var status = nearProximity ? NearProximity : (byte)0;
        if (tipDown)
            status |= TipSwitch;
        report[1] = status;

        BinaryPrimitives.WriteUInt16LittleEndian(report.AsSpan(2), x);
        BinaryPrimitives.WriteUInt16LittleEndian(report.AsSpan(4), y);
        BinaryPrimitives.WriteUInt16LittleEndian(report.AsSpan(6), Math.Min(pressure, MaxPressure));

        // Byte 8 is padding: it only exists so the report is exactly as long as the descriptor says.
        report[8] = 0;
        return report;
    }
}
