using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A regression review found the fallback latch that could never release itself: when a tablet attach failed the program
/// latched "vmulti" for display purposes, but the same latch decided whether to try the tablet at all, so the 60-second
/// retry restarted the virtual pen instead. One failed attach became "restart the process to recover".
/// </summary>
public class BackendFallbackTests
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
    public void TheRetryClearsTheLatchBeforeItStarts()
    {
        var source = Window();
        var retry = source.IndexOf("retry: clearing the temporary backend fallback", StringComparison.Ordinal);

        Assert.True(retry > 0, "the retry path has to clear the latch, or it retries the wrong backend");

        var start = source.IndexOf("StartBackgroundCapture();", retry, StringComparison.Ordinal);
        Assert.True(start > retry, "the latch must be cleared before the retry starts");
    }

    [Fact]
    public void ChoosingABackendOutvotesAnOldFallback()
    {
        var source = Window();

        Assert.Contains("backend chosen: clearing the temporary fallback", source, StringComparison.Ordinal);
    }

    [Fact]
    public void InstallingTheDriverAlsoReleasesIt()
    {
        var source = Window();
        var install = source.IndexOf("VirtualTabletBackend.ClearDriverVerdict();", StringComparison.Ordinal);
        Assert.True(install > 0);

        var after = source[install..(install + 400)];
        Assert.Contains("_effectiveBackendOverride = null;", after, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLatchIsNeverPersisted()
    {
        // a temporary fallback must not rewrite the player's choice in the settings file
        var source = Window();
        var latching = source.IndexOf("Deliberately NOT saved", StringComparison.Ordinal);
        Assert.True(latching > 0, "the latch should carry the reason it is not saved");

        // no SaveSettings between the comment and the assignment it explains
        var after = source[latching..(latching + 300)];
        Assert.DoesNotContain("SaveSettings", after[..after.IndexOf("_effectiveBackendOverride", StringComparison.Ordinal)], StringComparison.Ordinal);
    }
}
