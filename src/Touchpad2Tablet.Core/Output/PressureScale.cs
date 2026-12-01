namespace Touchpad2Tablet.Core.Output;

/// <summary>
/// Converts the stored pressure (15 bit, the range the VMulti pen declares) to whatever range the
/// active output declares. A plain cast would silently change what a pressure threshold means when
/// the user switches backends.
/// </summary>
public static class PressureScale
{
    /// <summary>Largest pressure the VMulti pen report declares.</summary>
    public const int SourceMax = VMultiProtocol.MaxPressure15Bit;

    /// <summary>Scales <paramref name="storedPressure"/> into <c>0..targetMax</c>.</summary>
    public static ushort ToTarget(int storedPressure, ushort targetMax)
    {
        if (targetMax == 0)
            return 0;

        var clamped = Math.Clamp(storedPressure, 0, SourceMax);
        return (ushort)Math.Round(clamped / (double)SourceMax * targetMax);
    }
}
