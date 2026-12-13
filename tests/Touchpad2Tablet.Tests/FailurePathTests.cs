using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Two reviews found the same shape of defect in the "something went wrong" paths: the comment claimed a retry that
/// did not exist, and the exit path could leave a tray icon or a reader thread behind. These hold the fixes.
/// </summary>
public class FailurePathTests
{
    private static string Window()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));
    }

    [Fact]
    public void AFailedSaveSchedulesItsOwnRetry()
    {
        var source = Window();

        Assert.Contains("settings save failed, retrying in 5s", source, StringComparison.Ordinal);
        Assert.Contains("_saveDebounce.Interval = TimeSpan.FromSeconds(5)", source, StringComparison.Ordinal);
        Assert.Contains("_saveDebounce.Start()", source, StringComparison.Ordinal);

        // the old comment promised a retry that the stopped timer never performed
        Assert.DoesNotContain("the next tick or the close handler\n            // retries", source);
    }

    [Fact]
    public void AFailedReportCannotBeCopiedAsIfItWereThisOne()
    {
        var source = Window();

        Assert.Contains("_reportJson = null;", source, StringComparison.Ordinal);
        Assert.Contains("must not fall back to an older file", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheExitWaitsAsLongAsOneDetachCanTake()
    {
        var source = Window();

        // the backend allows 8 s per detach; waiting 3 s left a mounted ghost behind
        Assert.Contains("WaitForShutdown(TimeSpan.FromSeconds(8))", source, StringComparison.Ordinal);
        Assert.DoesNotContain("WaitForShutdown(TimeSpan.FromSeconds(3))", source);
    }

    [Fact]
    public void TheTrayIsDisposedEvenWhenDeviceReleaseThrows()
    {
        var source = Window();

        var index = source.IndexOf("previous reader did not stop cleanly; leaving device objects", StringComparison.Ordinal);
        Assert.True(index > 0);

        var tail = source[index..];
        Assert.Contains("finally", tail, StringComparison.Ordinal);
        Assert.Contains("_tray.Dispose()", tail, StringComparison.Ordinal);
    }

    [Fact]
    public void CaptureIsStoppedOnlyOnceOnExit()
    {
        var source = Window();
        var closing = source[source.IndexOf("private void MainWindow_Closing", StringComparison.Ordinal)..];

        var stops = closing.Split(new[] { "StopCapture();" }, StringSplitOptions.None).Length - 1;

        Assert.True(stops <= 1, $"StopCapture is called {stops} times while closing");
    }
}
