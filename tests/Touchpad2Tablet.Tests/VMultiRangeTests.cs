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
            Reports.Add((byte[])report.Clone());
            bytes = Fail ? 0 : report.Length;
            error = Fail ? "simulated disconnect" : "";
            return !Fail;
        }
        public void Dispose() { }
    }

    private static VMultiPenOutput Open(Channel writer) =>
        new(new VMultiPenChannel("", "", "", 0, 0, 65, 10, 5, 32767, 8191), writer);

    [Fact]
    public void OnlyChangedAndSuccessfulReportsCountAsWrites()
    {
        var channel = new Channel();
        using var pen = Open(channel);
        Assert.True(pen.SendPenIfChanged(0.3, 0.4, false, 0));
        Assert.False(pen.SendPenIfChanged(0.3, 0.4, false, 500));
        Assert.True(pen.SendPenIfChanged(0.3, 0.4, true, 500));
        Assert.True(pen.SendPenIfChanged(0.3, 0.4, true, 600));
        Assert.Equal(3, channel.Reports.Count);
        channel.Fail = true;
        Assert.Throws<IOException>(() => pen.SendPenIfChanged(0.4, 0.4, true, 600));
        channel.Fail = false;
        Assert.True(pen.SendPenIfChanged(0.4, 0.4, true, 600));
        pen.Release();
        Assert.True(pen.SendPenIfChanged(0.4, 0.4, true, 600));
    }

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
    public void PressureAndTiltCanChangeWithoutMovement()
    {
        var channel = new Channel();
        using var pen = Open(channel);
        pen.SendPen(0, 1, true, 100);
        pen.SendPen(0, 1, true, 200);
        pen.SendPen(0, 1, true, 200, -10, 9);
        Assert.Equal(3, channel.Reports.Count);
        Assert.Equal(VMultiProtocol.BuildPenReport(0, 32767, true, 200, -10, 9), channel.Reports[2]);
        pen.Release();
        Assert.Equal(VMultiProtocol.BuildPenReleaseReport(0, 32767), channel.Reports[3]);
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
