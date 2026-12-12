using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The live hint and the "one step left" box have to speak from the same decision. They used to read different
/// state, so the screen could ask for a driver and, two lines lower, promise that opening the game is enough.
/// </summary>
public class LiveHintUsesFirstStepTests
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
    public void ABlockingStepReplacesTheVerdictHint()
    {
        var source = Window();
        var start = source.IndexOf("private void UpdateLiveHint()", StringComparison.Ordinal);
        Assert.True(start > 0);

        var body = source.Substring(start, Math.Min(1400, source.Length - start));

        Assert.Contains("CurrentFirstStep()", body, StringComparison.Ordinal);
        Assert.Contains("step.Blocking", body, StringComparison.Ordinal);

        // the blocking branch has to come first, and it has to leave before the verdict branch is reached
        var blockingAt = body.IndexOf("if (step.Blocking)", StringComparison.Ordinal);
        var verdictAt = body.IndexOf("top is not null && top.Severity", StringComparison.Ordinal);
        Assert.True(blockingAt > 0, "the blocking branch is missing");
        Assert.True(verdictAt > blockingAt, "the verdict branch runs before the blocking branch");

        var blockingBlock = body[blockingAt..verdictAt];
        Assert.Contains("return;", blockingBlock, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDriverBoxIsRefreshedFromTheSameTick()
    {
        var source = Window();
        var start = source.IndexOf("private void UpdateLiveHint()", StringComparison.Ordinal);
        var body = source.Substring(start, Math.Min(1400, source.Length - start));

        Assert.Contains("UpdateDriverPrompt()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ThereIsOneRenderingPathForHintText()
    {
        var source = Window();

        // both sources go through ShowLiveHint; a copy-pasted second copy is what drifted last time
        Assert.Contains("private void ShowLiveHint(", source, StringComparison.Ordinal);
        Assert.Equal(1, CountOccurrences(source, "LiveHintText.Visibility = Visibility.Visible"));
    }

    private static int CountOccurrences(string text, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }

        return count;
    }
}
