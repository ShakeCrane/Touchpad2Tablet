using System;
using System.IO;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The filter had four names and two different "it did not install" sentences. The checkbox caption is now the only
/// name, and the sentence that explains the failure lives in one place.
/// </summary>
public class FilterAdviceTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string AllSource() =>
        string.Join("\n", Directory
            .GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText));

    [Fact]
    public void TheNameIsTheCheckboxCaption()
    {
        var xaml = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

        // if these drift apart, the advice names something the player cannot find
        Assert.Contains(FilterAdvice.Name, xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMissingSentenceIsWrittenOnce()
    {
        var copies = AllSource().Split("现在触摸板的相对移动会和绝对笔抢光标").Length - 1;

        Assert.True(copies <= 1, $"the sentence appears {copies} times; it should live only in FilterAdvice");
    }

    [Fact]
    public void NobodyCallsItByAnotherName()
    {
        var source = AllSource();

        // the old shorthand names that read like different features
        Assert.DoesNotContain("鼠标来源过滤", source);
        Assert.DoesNotContain("鼠标过滤没有在运行", source);
    }

    [Fact]
    public void TheAdviceSaysThePenStillWorksAndWhatToDo()
    {
        Assert.Contains("仍然可用", FilterAdvice.Missing, StringComparison.Ordinal);
        Assert.Contains("高级设置", FilterAdvice.Fix, StringComparison.Ordinal);
        Assert.Contains("放行", FilterAdvice.Fix, StringComparison.Ordinal);
    }
}
