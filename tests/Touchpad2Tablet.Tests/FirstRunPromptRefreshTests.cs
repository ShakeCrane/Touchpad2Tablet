using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Three separate prompts tell the first-run player what to do: the "one step left" box, the live hint, and the
/// first-run note. They read different state, so any path that changes the backend has to refresh them - otherwise
/// the box keeps asking for a driver that is no longer in play.
/// </summary>
public class FirstRunPromptRefreshTests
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

    private static string MethodBody(string source, string signature)
    {
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start > 0, signature + " was not found");

        var depth = 0;
        var started = false;
        for (var index = start; index < Math.Min(source.Length, start + 8000); index++)
        {
            if (source[index] == '{')
            {
                depth++;
                started = true;
            }
            else if (source[index] == '}')
            {
                depth--;
                if (started && depth == 0)
                    return source[start..index];
            }
        }

        return source[start..];
    }

    [Fact]
    public void ApplyingRecommendedSettingsRefreshesThePrompts()
    {
        var body = MethodBody(Window(), "private void QuickSetup_Click(");

        Assert.Contains("UpdateDriverPrompt()", body, StringComparison.Ordinal);
        Assert.Contains("UpdateFirstRunNote()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ChangingTheBackendRefreshesThePrompts()
    {
        var body = MethodBody(Window(), "private void OutputBackend_SelectionChanged(");

        Assert.Contains("UpdateDriverPrompt()", body, StringComparison.Ordinal);
        Assert.Contains("UpdateFirstRunNote()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void NoButtonPromisesThatTheVirtualPenNeedsNoDriver()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        var xaml = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml"));

        // both backends install a driver package: one is USB/IP, the other is VMulti
        Assert.DoesNotContain("无需驱动", xaml);
    }
}
