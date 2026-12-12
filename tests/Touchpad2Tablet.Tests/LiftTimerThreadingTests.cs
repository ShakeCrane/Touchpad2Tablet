using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The Raw Input thread's dispatcher only pumps Win32 messages, so a DispatcherTimer created there never ticks.
/// That shipped once: the deferred lift never confirmed and the pen stayed down for thirty seconds. This guard
/// keeps the timer creation behind the UI-dispatcher gate.
/// </summary>
public class LiftTimerThreadingTests
{
    private static string Source()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
    }

    [Fact]
    public void TheLiftTimerIsOnlyCreatedOnTheUiDispatcher()
    {
        var source = Source();

        var start = source.IndexOf("private void StartLiftTimer()", StringComparison.Ordinal);
        Assert.True(start > 0, "StartLiftTimer was not found");

        var body = source.Substring(start, Math.Min(900, source.Length - start));

        // the access check must come before the creation
        var check = body.IndexOf("Dispatcher.CheckAccess()", StringComparison.Ordinal);
        var create = body.IndexOf("CreateLiftTimer()", StringComparison.Ordinal);

        Assert.True(check > 0, "StartLiftTimer no longer checks the dispatcher");
        Assert.True(create > check, "the timer is created before the dispatcher check");
    }

    [Fact]
    public void DeferringFromAnotherThreadMarshalsToTheUiThread()
    {
        var source = Source();

        var start = source.IndexOf("private bool TryDeferLift()", StringComparison.Ordinal);
        Assert.True(start > 0, "TryDeferLift was not found");

        var body = source.Substring(start, Math.Min(1600, source.Length - start));

        Assert.Contains("Dispatcher.CheckAccess()", body, StringComparison.Ordinal);
        Assert.Contains("Dispatcher.BeginInvoke", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ATimerThatCannotRunFallsBackToLiftingImmediately()
    {
        var source = Source();

        // a pen that never lifts is worse than one that lifts a frame early
        Assert.Contains("lifting immediately instead", source, StringComparison.Ordinal);
    }
}
