using System;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A conclusion from the 30-second observation window stops being true after a while. Until now that expiry was one
/// inline condition in the window, so the only way to check it was to wait.
/// </summary>
public class DiagnoseFindingCacheTests
{
    private static DiagnosticFinding Finding() => new(DiagnosticAnalyzer.High, "diagnose-no-frames", "x");

    [Fact]
    public void AFreshConclusionIsKept()
    {
        var now = DateTimeOffset.UtcNow;

        var kept = Finding();
        Assert.Same(kept, DiagnoseFindingCache.Recent(now, now.AddSeconds(-30), kept));
    }

    [Fact]
    public void AnOldConclusionIsDropped()
    {
        var now = DateTimeOffset.UtcNow;

        // twenty minutes later the report must not still be marked by a window that has long expired
        Assert.Null(DiagnoseFindingCache.Recent(now, now.AddMinutes(-20), Finding()));
    }

    [Fact]
    public void TheEdgeIsTheLifetimeNotSomeOtherNumber()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.True(DiagnoseFindingCache.IsRecent(now, now - DiagnoseFindingCache.Lifetime + TimeSpan.FromSeconds(1)));
        Assert.False(DiagnoseFindingCache.IsRecent(now, now - DiagnoseFindingCache.Lifetime));
    }

    [Fact]
    public void NoConclusionAtAllIsNullNotAnError()
    {
        Assert.Null(DiagnoseFindingCache.Recent(DateTimeOffset.UtcNow, null, null));
        Assert.Null(DiagnoseFindingCache.Recent(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null));
    }

    [Fact]
    public void TheWindowAndTheReportUseTheSameLifetime()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), DiagnoseFindingCache.Lifetime);
    }
}
