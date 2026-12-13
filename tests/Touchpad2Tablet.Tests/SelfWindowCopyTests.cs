using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// On the running build the header said "未识别前台程序" while the body said "你正看着这个窗口". Two explanations of
/// one state on one screen. These hold the fix: every surface names this window when it is the one in front.
/// </summary>
public class SelfWindowCopyTests
{
    private static FirstStepAdvice Ready(bool isSelf) => FirstStep.Choose(
        driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
        capturing: false, foregroundApplication: null, tipDownOnContact: true,
        foregroundMatchesRules: false, foregroundIsSelf: isSelf);

    [Fact]
    public void OurOwnWindowIsNamedInsteadOfOpenOsu()
    {
        var step = Ready(isSelf: true);

        Assert.Contains("现在切到 osu! 就会生效", step.Sentence);
        Assert.Contains("按设计不采集", step.Sentence);
        Assert.DoesNotContain("打开 osu! 就会自动生效", step.Sentence);
    }

    [Fact]
    public void NothingInFrontKeepsThePlainSentence()
    {
        var step = Ready(isSelf: false);

        Assert.Contains("打开 osu! 就会自动生效", step.Sentence);
    }

    [Fact]
    public void NeitherSentenceBlocks()
    {
        Assert.False(Ready(true).Blocking);
        Assert.False(Ready(false).Blocking);
    }

    [Fact]
    public void TheWindowNamesItsOwnStateOnEverySurface()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        var window = System.IO.File.ReadAllText(System.IO.Path.Combine(directory!.FullName, "src",
            "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        // header chip, foreground line, and the step card all read the same fact
        Assert.Contains("本程序窗口在前台", window, System.StringComparison.Ordinal);
        Assert.Contains("本程序窗口（按设计不采集）", window, System.StringComparison.Ordinal);
        Assert.Contains("foregroundIsSelf: _foregroundIsSelf", window, System.StringComparison.Ordinal);
    }
}
