using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Two extreme-input leftovers: the USB/IP listener accepted unlimited sessions (each one runs a completion loop drawing
/// from the same pen queue, so a stale socket can steal the samples the real client should get), and the observation
/// window's conclusion was aged with the wall clock, so a clock set back kept an old finding alive.
/// </summary>
public class ResourceLimitTests
{
    private static string Root()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void TheListenerRefusesMoreSessionsThanItCanServe()
    {
        var server = System.IO.File.ReadAllText(System.IO.Path.Combine(Root(), "src",
            "Touchpad2Tablet.VirtualTablet", "UsbIpServer.cs"));

        Assert.Contains("MaxConnections", server, System.StringComparison.Ordinal);
        Assert.Contains("connection refused: too many open sessions", server, System.StringComparison.Ordinal);
    }

    [Fact]
    public void AnOldConclusionEndsWhenMeasuredMonotonically()
    {
        var lifetime = DiagnoseFindingCache.Lifetime.TotalMilliseconds;

        Assert.True(DiagnoseFindingCache.IsRecentMonotonic(nowMs: 100_000, observedAtMs: 100_000 - (long)lifetime + 1));
        Assert.False(DiagnoseFindingCache.IsRecentMonotonic(nowMs: 100_000, observedAtMs: 100_000 - (long)lifetime - 1));
    }

    [Fact]
    public void AClockSetBackDoesNotKeepTheConclusionAlive()
    {
        // the observation is one hour in the "future" relative to the reading, which is what a clock change produces
        Assert.False(DiagnoseFindingCache.IsRecentMonotonic(nowMs: 1_000, observedAtMs: 3_600_000));
    }

    [Fact]
    public void NoConclusionMeansNothingToKeep()
    {
        Assert.False(DiagnoseFindingCache.IsRecentMonotonic(nowMs: 5_000, observedAtMs: 0));
        Assert.Null(DiagnoseFindingCache.RecentMonotonic(5_000, 4_000, finding: null));
    }
}
