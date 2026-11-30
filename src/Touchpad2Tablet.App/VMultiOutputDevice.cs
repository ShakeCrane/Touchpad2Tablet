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

    public void SendPen(ushort x, ushort y, bool tipDown = true, ushort pressure = 0)
    {
        var channel = _output.Channel;
        var max = channel.MaxCoordinate == 0 ? 32767d : channel.MaxCoordinate;
        _output.SendPen(x / max, y / max, tipDown, pressure);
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
