using System;
using System.IO;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Installing to a second folder leaves two copies that take turns owning the version-free single-instance lock: the one
/// already running keeps the window, and the newly installed build looks like it did nothing. Nothing in the program
/// mentioned it.
/// </summary>
public class DuplicateCopyTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void ACopyInAnotherFolderIsFound()
    {
        var current = Path.Combine(Root(), "publish", "win-x64", "Touchpad2Tablet.exe");
        var other = Path.Combine(Root(), "README.md");   // any existing file stands in for the other copy

        Assert.Equal(other, DuplicateCopy.FindOther(current, other));
    }

    [Fact]
    public void ThisBuildIsNotReportedAsItself()
    {
        var current = Path.Combine(Root(), "README.md");

        Assert.Null(DuplicateCopy.FindOther(current, current));
    }

    [Fact]
    public void MissingAndEmptyCandidatesAreIgnored()
    {
        var current = Path.Combine(Root(), "README.md");

        Assert.Null(DuplicateCopy.FindOther(current, string.Empty, null!,
            Path.Combine(Root(), "does-not-exist-12345.exe")));
    }

    [Fact]
    public void NothingIsReportedWithoutAKnownCurrentPath()
    {
        Assert.Null(DuplicateCopy.FindOther(string.Empty, Path.Combine(Root(), "README.md")));
    }

    [Fact]
    public void TheWindowLogsTheDuplicate()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("another copy of the program is installed", window, StringComparison.Ordinal);
        Assert.Contains("DuplicateCopy.FindOther", window, StringComparison.Ordinal);
    }
}
