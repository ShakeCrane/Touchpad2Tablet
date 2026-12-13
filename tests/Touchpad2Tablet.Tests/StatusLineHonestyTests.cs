using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The status lines used to state one fixed reason for "not capturing". Running the build showed the screen claiming
/// the player was looking at the window while the detector had reported nothing at all.
/// </summary>
public class StatusLineHonestyTests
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
    public void TheStateLineDependsOnWhatWasDetected()
    {
        var source = Window();

        Assert.Contains("_foregroundIsSelf\n                ? \"当前状态：已暂停（你正在看这个窗口，按设计不采集）\"",
            source.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("\"当前状态：已暂停（当前没有采集）\"", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheServiceLineAlsoHasBothCases()
    {
        var source = Window();

        Assert.Contains("你正看着这个窗口，所以按设计暂停了", source, StringComparison.Ordinal);
        Assert.Contains("没有读到前台程序，或前台不在白名单里", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NoLineClaimsTheWindowIsInFrontWithoutChecking()
    {
        var source = Window();

        // the sentence may only appear inside a branch that tests _foregroundIsSelf
        var index = source.IndexOf("你正看着这个窗口", StringComparison.Ordinal);
        Assert.True(index > 0);

        var before = source[Math.Max(0, index - 400)..index];
        Assert.Contains("_foregroundIsSelf", before, StringComparison.Ordinal);
    }
}
