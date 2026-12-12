using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The first screen had three prompts that said overlapping things. The card at the top now owns "what to do
/// next"; the note below it must stay silent except for the two states the card cannot express.
/// </summary>
public class FirstRunNoteScopeTests
{
    private static string MethodBody()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        var source = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

        var start = source.IndexOf("private void UpdateFirstRunNote()", StringComparison.Ordinal);
        Assert.True(start > 0, "UpdateFirstRunNote was not found");

        var depth = 0;
        var started = false;
        for (var index = start; index < source.Length; index++)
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
    public void TheNoteOnlySpeaksUpForCorruptProfilesAndSafeMode()
    {
        var body = MethodBody();

        Assert.Contains("SettingsStore.ProfileCorrupt", body, StringComparison.Ordinal);
        Assert.Contains("SettingsStore.ForceSafeMode", body, StringComparison.Ordinal);

        // and it hides itself otherwise
        Assert.Contains("FirstRunText.Visibility = Visibility.Collapsed", body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheNoteNoLongerRestatesReadiness()
    {
        var body = MethodBody();

        // these were the duplicate sentences next to the top card
        Assert.DoesNotContain("已经准备好了", body);
        Assert.DoesNotContain("白名单里已有 osu!", body);
        Assert.DoesNotContain("打开游戏就会生效", body);
    }
}
