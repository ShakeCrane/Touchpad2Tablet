using System;
using System.IO;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A support review found three things the log could not say: when a line was written (only a time, so two files
/// could not be stitched across midnight), how many samples the virtual tablet had to drop, and that the rule lists
/// had been edited at all.
/// </summary>
public class LogContentTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void LogLinesCarryTheDate()
    {
        var log = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "AppLog.cs"));

        Assert.Contains("yyyy-MM-dd HH:mm:ss.fff", log, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWindowLogsRuleListEdits()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("rule list: adding", window, StringComparison.Ordinal);
        Assert.Contains("activation mode: ", window, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStatsLineReportsSamplesTheBackendDropped()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("outputDropped=", window, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBackendCountsWhatItHadToDrop()
    {
        var state = new VirtualTabletState();

        // nothing dropped yet
        Assert.Equal(0, state.DroppedCount);

        // publishing far more than the queue holds must count the losses instead of hiding them
        for (var i = 0; i < VirtualTabletState.MaxPendingReports + 5; i++)
            state.Publish((ushort)i, (ushort)i, tipDown: false, pressure: 0);

        Assert.True(state.DroppedCount > 0);
        Assert.Equal(5, state.DroppedCount);
    }
}
