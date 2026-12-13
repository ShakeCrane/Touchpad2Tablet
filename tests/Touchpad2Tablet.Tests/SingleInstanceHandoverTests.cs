using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An upgrade review found the worst "the update did nothing" experience: the single-instance lock carries no version, so
/// launching a freshly installed build while an old copy sat in the tray made the new process exit silently and bring the
/// old window forward.
/// </summary>
public class SingleInstanceHandoverTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string App() => File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "App.xaml.cs"));

    [Fact]
    public void TheHandOverIsRecorded()
    {
        var source = App();

        Assert.Contains("single instance: another copy is already running", source, StringComparison.Ordinal);
        Assert.Contains("ReportOtherInstanceAndExit", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ADifferentBuildIsExplainedToThePlayer()
    {
        var source = App();

        // the sentence a player needs when a fresh install appears to do nothing
        Assert.Contains("已经有一个旧版本在运行", source, StringComparison.Ordinal);
        Assert.Contains("请先在托盘图标上右键", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOtherCopyIsIdentifiedByVersionAndFile()
    {
        var source = App();

        Assert.Contains("FindRunningInstance", source, StringComparison.Ordinal);
        Assert.Contains("FileVersionInfo.GetVersionInfo", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMutexItselfStaysVersionAgnostic()
    {
        var source = App();

        // a version-specific name would let two builds run at once and fight over the same tablet
        Assert.Contains(@"Local\Touchpad2Tablet.Instance", source, StringComparison.Ordinal);
    }
}
