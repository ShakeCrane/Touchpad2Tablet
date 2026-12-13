using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A support review asked the question every log has to answer: "the cursor does not move in game". The log could
/// show that capture started and that writes were attempted, but not whether the pad reported anything - the two most
/// common causes looked exactly the same in it.
/// </summary>
public class LogDiagnosabilityTests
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
    public void TheStatsLineSaysHowManyReportsThePadSent()
    {
        var source = Window();

        // "raw=N frames=N" is the pair that separates "never reported" from "reported and dropped"
        Assert.Contains("stats: raw={rawReports} frames={frames} decoded={decoded}", source, StringComparison.Ordinal);
        Assert.Contains("raw={rawReports}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AZeroFrameSessionStillWritesStats()
    {
        var source = Window();

        // the early return made the interesting case silent
        Assert.DoesNotContain("if (frames == _lastStatsFrames && penWrites == _lastStatsPenWrites)\n            return;", source);
    }

    [Fact]
    public void TheActivationDecisionIsLogged()
    {
        var source = Window();

        Assert.Contains("activation: -> ", source, StringComparison.Ordinal);
        Assert.Contains("reason={DescribeActivationReason()}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheStopLineRecordsTheNumbersThatAreAboutToBeCleared()
    {
        var source = Window();

        Assert.Contains("capture stop: longestGap=", source, StringComparison.Ordinal);

        var stopIndex = source.IndexOf("capture stop: longestGap=", StringComparison.Ordinal);
        var resetIndex = source.IndexOf("_longestPenGapMs = 0;", StringComparison.Ordinal);

        // The field must be reset, and only after the line that records it. The old form allowed "never reset",
        // which is exactly the bug it was meant to catch.
        Assert.True(resetIndex > 0, "the gap must be cleared at the end of a session");
        Assert.True(resetIndex > stopIndex, "the gap is cleared before it is logged");
    }
}
