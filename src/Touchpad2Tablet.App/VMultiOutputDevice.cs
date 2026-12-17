using Touchpad2Tablet.Core.Output;

namespace Touchpad2Tablet.App;

/// <summary>
/// App-facing wrapper around <see cref="VMultiPenOutput"/>. The previous implementation wrote a
/// six-byte digitizer report, but the signed vmulti.sys report descriptor declares a ten-byte
/// pen report (report id 5), so every write was silently discarded while WriteFile still
/// reported success. The real layout now lives in one place (VMultiProtocol) and is verified by
/// the tools/Touchpad2Tablet.Diagnostics probe.
/// </summary>
internal sealed class VMultiOutputDevice : IDisposable
{
    private readonly VMultiPenOutput _output;

    private VMultiOutputDevice(VMultiPenOutput output) => _output = output;

    public static bool IsPresent(out string detail) =>
        VMultiPenOutput.TryOpen(out var output, out detail) && Release(output);

    public static bool TryOpen(out VMultiOutputDevice? output, out string detail)
    {
        if (!VMultiPenOutput.TryOpen(out var penOutput, out detail) || penOutput is null)
        {
            output = null;
            return false;
        }

        output = new VMultiOutputDevice(penOutput);
        return true;
    }

    private static bool Release(VMultiPenOutput? output)
    {
        output?.Dispose();
        return output is not null;
    }

    /// <summary>
    /// Sends one absolute sample. Callers pass 0..32767 regardless of the channel's bit depth; the inner
    /// pen output scales again to <c>MaxCoordinate</c>. Dividing by the channel maximum here instead would
    /// double-scale a 14-bit channel (0..32767 / 16383 clamps to 1), leaving the pen stuck in the lower
    /// right corner for everything past half the touchpad.
    /// </summary>
    public bool SendPen(ushort x, ushort y, bool tipDown, ushort pressure = 0)
    {
        return _output.SendPenIfChanged(x / 32767d, y / 32767d, tipDown, pressure);
    }

    public void Release()
    {
        _output.Release();
    }

    public void Dispose()
    {
        _output.Dispose();
    }
}
