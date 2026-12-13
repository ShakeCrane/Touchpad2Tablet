using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A privacy review left three loose ends: one trace line was unthrottled while its twin was not, generated reports
/// accumulated forever while the log trimmed itself, and the log folder had no way in from the interface.
/// </summary>
public class LogHousekeepingTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Window() => File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App",
        "MainWindow.xaml.cs"));

    [Fact]
    public void BothTraceLinesAreThrottled()
    {
        var source = Window();
        var sites = source.Split("tablet report: out of range").Length - 1;

        Assert.Equal(2, sites);

        // every one of them must sit behind the throttle, or the ring buffer is flushed at frame rate
        var throttled = source.Split("NoteTraceThrottled()").Length - 1;
        Assert.True(throttled >= 3, "both out-of-range lines and the report trace should be throttled");
    }

    [Fact]
    public void GeneratedReportsAreTrimmed()
    {
        var reports = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        Assert.Contains("MaxReportsKept", reports, StringComparison.Ordinal);
        Assert.Contains("TrimOldReports", reports, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogFolderCanBeOpenedFromTheInterface()
    {
        var xaml = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));
        var window = Window();

        Assert.Contains("OpenLogFolder_Click", xaml, StringComparison.Ordinal);
        Assert.Contains("private void OpenLogFolder_Click", window, StringComparison.Ordinal);
        Assert.Contains("AppLog.LogDirectory", window, StringComparison.Ordinal);
    }
}
