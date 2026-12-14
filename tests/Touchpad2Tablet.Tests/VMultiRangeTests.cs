using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.Core.Output;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class VMultiRangeTests
{
    private sealed class Channel : IHidReportWriter
    {
        public readonly List<byte[]> Reports = new();
        public bool Fail;
        public bool TryWriteReport(byte[] report, out int bytes, out string error)
        {
            Reports.Add(report);
            bytes = Fail ? 0 : report.Length;
            error = Fail ? "simulated disconnect" : "";
            return !Fail;
        }
        public void Dispose() { }
    }

    private static VMultiPenOutput Open(Channel writer) =>
        new(new VMultiPenChannel("", "", "", 0, 0, 65, 10, 5, 32767, 8191), writer);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReleaseAlwaysLeavesRangeAndSamePositionCanReenter(bool down)
    {
        var channel = new Channel();
        using var pen = Open(channel);
        pen.SendPen(0, 0, down, 0);
        pen.SendPen(0, 0, down, 0);
        Assert.Single(channel.Reports);
        pen.Release();
        pen.Release();
        Assert.Equal(2, channel.Reports.Count);
        Assert.Equal(VMultiProtocol.BuildPenReleaseReport(0, 0, 5), channel.Reports[1]);
        pen.SendPen(0, 0, down, 0);
        Assert.Equal(channel.Reports[0], channel.Reports[2]);
        pen.Disconnect();
        Assert.Equal(4, channel.Reports.Count);
    }

    [Fact]
    public void FailedLiftCanBeRetried()
    {
        var channel = new Channel();
        using var pen = Open(channel);
        pen.SendPen(.2, .6, false, 0);
        channel.Fail = true;
        pen.Release();
        channel.Fail = false;
        pen.Release();
        Assert.Equal(3, channel.Reports.Count);
        Assert.Equal(channel.Reports[1], channel.Reports[2]);
    }
}
