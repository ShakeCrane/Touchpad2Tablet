using System;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The report's runtime block says how long the session ran and how much CPU it used. Both answers have a "no
/// session" case, and both must never come out negative - a report that claims -1 seconds is worse than one that
/// says zero.
/// </summary>
public class SessionTimingTests
{
    [Fact]
    public void NoSessionMeansZeroSeconds()
    {
        Assert.Equal(0, SessionTiming.CaptureSeconds(DateTimeOffset.UtcNow, null));
    }

    [Fact]
    public void SecondsAreMeasuredFromTheStart()
    {
        var now = new DateTimeOffset(2026, 12, 13, 7, 0, 10, TimeSpan.Zero);
        var started = new DateTimeOffset(2026, 12, 13, 7, 0, 0, TimeSpan.Zero);

        Assert.Equal(10, SessionTiming.CaptureSeconds(now, started), 3);
    }

    [Fact]
    public void AClockThatWentBackwardsCannotProduceNegativeSeconds()
    {
        var now = new DateTimeOffset(2026, 12, 13, 7, 0, 0, TimeSpan.Zero);
        var started = new DateTimeOffset(2026, 12, 13, 7, 0, 30, TimeSpan.Zero);

        Assert.Equal(0, SessionTiming.CaptureSeconds(now, started));
    }

    [Fact]
    public void NoSessionMeansMinusOneForCpu()
    {
        // -1 is the documented "not attributable", distinct from a real zero
        Assert.Equal(-1, SessionTiming.SessionCpuMs(1234.5, null));
    }

    [Fact]
    public void SessionCpuIsTheDifference()
    {
        Assert.Equal(250, SessionTiming.SessionCpuMs(1750, 1500), 3);
    }

    [Fact]
    public void RestartingTheProcessCannotProduceNegativeCpu()
    {
        Assert.Equal(0, SessionTiming.SessionCpuMs(10, 5000));
    }
}
