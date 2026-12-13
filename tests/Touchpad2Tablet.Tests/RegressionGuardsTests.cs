using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A regression review compared the last twenty releases against the code and found several of them undoing each other:
/// a driver verdict that was never cleared, a hide call that ran before the show calls that cancelled it, and card
/// actions with no handler.
/// </summary>
public class RegressionGuardsTests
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
    public void TheDriverRuleHasNoHalfWrittenTwin()
    {
        var source = Window();

        // both spellings, because "is not null" is the same decision written the other way round
        Assert.DoesNotContain("VirtualTabletBackend.ClientPath is null)", source.Replace(
            "VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive)", string.Empty));
        Assert.DoesNotContain("VirtualTabletBackend.ClientPath is not null", source);
    }

    [Fact]
    public void InstallingTheDriverClearsTheOldVerdict()
    {
        var window = Window();
        var backend = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "VirtualTabletBackend.cs"));

        Assert.Contains("ClearDriverVerdict", window, StringComparison.Ordinal);
        Assert.Contains("public static void ClearDriverVerdict", backend, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCardIsHiddenAfterItWouldOtherwiseBeShown()
    {
        var source = Window();
        var start = source.IndexOf("private void ShowLiveHint(", StringComparison.Ordinal);
        var hide = source.IndexOf("HideWhenNothingToDo(", start, StringComparison.Ordinal);
        var show = source.IndexOf("NextStepCard.Visibility = Visibility.Visible;", start, StringComparison.Ordinal);

        Assert.True(hide > show, "hiding before showing leaves the card on screen");
    }

    [Fact]
    public void EveryFirstStepActionHasAHandler()
    {
        var firstStep = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "FirstStep.cs"));
        var window = Window();

        var declared = Regex.Matches(firstStep, @"public const string \w+ = ""([a-z-]+)"";")
            .Select(match => match.Groups[1].Value)
            .Distinct();

        foreach (var action in declared)
        {
            var constant = Regex.Match(firstStep, @"public const string (\w+) = """ + Regex.Escape(action) + @""";")
                .Groups[1].Value;

            Assert.True(window.Contains($"case FirstStep.{constant}:", StringComparison.Ordinal),
                $"the action '{action}' has no handler, so its button does nothing");
        }
    }

    [Fact]
    public void PerFrameLogLinesAreThrottled()
    {
        var source = Window();
        var start = source.IndexOf("private ((double X, double Y) Output", StringComparison.Ordinal);
        var end = source.IndexOf("private IReadOnlyList<MonitorTarget>?", start, StringComparison.Ordinal);
        var perFrame = source[start..end];

        var lines = perFrame.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            if (!lines[index].Contains("AppLog.Write", StringComparison.Ordinal))
                continue;

            // the throttle may be on the same line or on the `if` that guards it
            var guarded = false;
            for (var back = 1; back <= 3 && index - back >= 0; back++)
                guarded |= lines[index - back].Contains("NoteTraceThrottled", StringComparison.Ordinal);

            Assert.True(guarded, $"a per-frame log line is unthrottled: {lines[index].Trim()}");
        }
    }

    [Fact]
    public void AStoppedSessionIsNoLongerTheCurrentOne()
    {
        var source = Window();

        // one bump when a session starts and one when it stops
        Assert.Equal(2, source.Split("Interlocked.Increment(ref _frameGeneration)").Length - 1);
    }
}
