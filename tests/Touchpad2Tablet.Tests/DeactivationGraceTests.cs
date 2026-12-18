using System;
using System.IO;
using Xunit;
using Touchpad2Tablet.Core.Input;
using Transition = Touchpad2Tablet.Core.Input.ActivationPolicy.Transition;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Switching to the browser and back used to stop capture immediately and detach the virtual tablet; re-attaching
/// takes up to eight seconds, during which lazer shows "No tablet detected". A short grace period covers the round
/// trip at the cost of at most one stray sample.
/// </summary>
public class DeactivationGraceTests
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

    [Theory]
    [InlineData(true, false, true, false, false, Transition.Wait)]
    [InlineData(true, true, true, false, false, Transition.Release)]
    [InlineData(true, true, true, true, false, Transition.Wait)]
    [InlineData(true, true, true, true, true, Transition.Wait)]
    [InlineData(true, true, false, true, false, Transition.Evaluate)]
    [InlineData(true, true, false, false, false, Transition.Evaluate)]
    [InlineData(false, true, false, false, false, Transition.Release)]
    [InlineData(false, true, false, true, false, Transition.Wait)]
    [InlineData(false, true, false, true, true, Transition.Evaluate)]
    [InlineData(false, false, false, false, false, Transition.Evaluate)]
    public void HandoffDoesNotPublishAnUnconfirmedRoute(bool matches, bool active, bool awaitingEdition,
        bool pendingStop, bool graceExpired, Transition expected) =>
        Assert.Equal(expected, ActivationPolicy.Next(matches, active, awaitingEdition, pendingStop, graceExpired));

    [Fact]
    public void LosingTheForegroundWaitsBeforeStopping()
    {
        var source = Window();

        Assert.Contains("DeactivationGrace", source, StringComparison.Ordinal);
        Assert.Contains("MonotonicClock.Deadline", source, StringComparison.Ordinal);
        Assert.Contains("_pendingDeactivationMs", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGraceIsShort()
    {
        var source = Window();
        var index = source.IndexOf("DeactivationGrace = TimeSpan.FromMilliseconds(", StringComparison.Ordinal);
        Assert.True(index > 0);

        var value = source[(index + "DeactivationGrace = TimeSpan.FromMilliseconds(".Length)..];
        var digits = new string(System.Linq.Enumerable.TakeWhile(value, char.IsDigit).ToArray());

        // long enough to cover an alt-tab, short enough that a real switch still stops promptly
        Assert.True(int.TryParse(digits, out var milliseconds), "the grace has a numeric value");
        Assert.InRange(milliseconds, 200, 1000);
    }

    [Fact]
    public void ComingBackCancelsThePendingStop()
    {
        var source = Window();
        var start = source.IndexOf("private void EvaluateActivationState()", StringComparison.Ordinal);
        var display = source.IndexOf("FollowGameDisplay(shouldBeActive)", start, StringComparison.Ordinal);
        var stop = source.IndexOf("StopCapture();", start, StringComparison.Ordinal);
        var reopen = source.IndexOf("Volatile.Write(ref _pendingDeactivationMs, 0);", start, StringComparison.Ordinal);
        Assert.True(display > start && stop > display && reopen > stop);
        Assert.Contains("shouldBeActive && !routeChanged", source[stop..reopen]);
    }
}
