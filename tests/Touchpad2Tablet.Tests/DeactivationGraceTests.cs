using System;
using System.IO;
using Xunit;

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
        var start = source.IndexOf("if (shouldBeActive)", StringComparison.Ordinal);
        var block = source[start..(start + 200)];

        Assert.Contains("Volatile.Write(ref _pendingDeactivationMs, 0);", block, StringComparison.Ordinal);
    }
}
