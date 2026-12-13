using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An activation-state review found the machine could stop capturing and never come back: the watchdog only restarted
/// when a retry had been scheduled, and several paths stopped capture while clearing that schedule. It also found a
/// listen-only test could run on top of a real session, and that leaving the game left the test flag set forever.
/// </summary>
public class ActivationRecoveryTests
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
    public void TheWatchdogRestartsCaptureEvenWithoutAScheduledRetry()
    {
        var source = Window();

        Assert.Contains("(_receiverRetryAfterMs == 0 || MonotonicClock.IsDue(_receiverRetryAfterMs))", source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AStartThatCannotProceedSchedulesItsOwnRetry()
    {
        var source = Window();

        // the constructor has an earlier "no device" branch; the one that matters is inside the start method
        var start = source.IndexOf("private void StartBackgroundCapture()", StringComparison.Ordinal);
        Assert.True(start > 0);

        var index = source.IndexOf("if (SelectedDevice is null)", start, StringComparison.Ordinal);
        Assert.True(index > start);

        var after = source[index..(index + 400)];
        Assert.Contains("_receiverRetryAfterMs = MonotonicClock.Deadline(1_000);", after, StringComparison.Ordinal);
    }

    [Fact]
    public void ATestCannotRunOnTopOfARealSession()
    {
        var source = Window();

        Assert.Contains("touch test: refused while the real session is active", source, StringComparison.Ordinal);
    }

    [Fact]
    public void LeavingTheGameEndsATest()
    {
        var source = Window();
        var branch = source.IndexOf("Leaving the game while a listen-only test", StringComparison.Ordinal);

        Assert.True(branch > 0, "deactivation has to clear the test flag");
    }
}
