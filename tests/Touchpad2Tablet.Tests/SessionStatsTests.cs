using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "It feels laggy" cannot be acted on. The diagnostics page now says how many frames arrived, how many pen writes
/// they produced, and the longest gap between two of them.
/// </summary>
public class SessionStatsTests
{
    [Fact]
    public void AFreshSessionSaysSo()
    {
        Assert.Equal("本次会话还没有记录到帧。", SessionStats.Empty.Summarize());
    }

    [Fact]
    public void TheNumbersAreAllPresent()
    {
        var text = new SessionStats(Frames: 1200, PenWrites: 1180, SlowWrites: 0, LongestGapMs: 34).Summarize();

        Assert.Contains("1200 帧", text);
        Assert.Contains("1180 次", text);
        Assert.Contains("34 ms", text);
        Assert.Contains("没有出现慢写笔", text);
    }

    [Fact]
    public void SlowWritesAreNamedAsTheCause()
    {
        var text = new SessionStats(900, 900, SlowWrites: 3, LongestGapMs: 120).Summarize();

        Assert.Contains("3 次", text);
        Assert.Contains("跟不上手指", text);
    }

    [Fact]
    public void WritingWithoutFramesStillReadsSensibly()
    {
        // e.g. a session that started mid-stroke
        var text = new SessionStats(Frames: 0, PenWrites: 5, SlowWrites: 0, LongestGapMs: 0).Summarize();

        Assert.DoesNotContain("还没有记录到帧", text);
        Assert.Contains("5 次", text);
    }
}
