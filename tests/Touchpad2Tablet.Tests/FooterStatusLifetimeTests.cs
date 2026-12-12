using System;
using System.IO;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The status line reports an event. Left alone it reads as current state from every tab: "输出范围已更新" was
/// still on screen minutes later, long after it had stopped meaning anything.
/// </summary>
public class FooterStatusLifetimeTests
{
    [Fact]
    public void AFreshMessageStays()
    {
        Assert.False(FooterStatusLifetime.ShouldClear("输出范围已更新", changedAtTick: 1_000, nowTick: 2_000));
    }

    [Fact]
    public void TheMessageGoesAwayAtTheBoundary()
    {
        Assert.False(FooterStatusLifetime.ShouldClear("x", 1_000,
            1_000 + FooterStatusLifetime.Milliseconds - 1));
        Assert.True(FooterStatusLifetime.ShouldClear("x", 1_000,
            1_000 + FooterStatusLifetime.Milliseconds));
    }

    [Fact]
    public void AnEmptyLineIsLeftAlone()
    {
        // otherwise the timer would keep "clearing" nothing every couple of seconds
        Assert.False(FooterStatusLifetime.ShouldClear("", 1_000, 60_000));
        Assert.False(FooterStatusLifetime.ShouldClear(null, 1_000, 60_000));
    }

    [Fact]
    public void TheLifetimeIsLongEnoughToRead()
    {
        Assert.InRange(FooterStatusLifetime.Milliseconds, 4_000, 15_000);
    }

    [Fact]
    public void TheWindowActuallyExpiresIt()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        var source = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

        // the rule is only useful when a tick calls it
        Assert.Contains("ExpireFooterStatus();", source, StringComparison.Ordinal);
        Assert.Contains("FooterStatusLifetime.ShouldClear", source, StringComparison.Ordinal);
    }
}
