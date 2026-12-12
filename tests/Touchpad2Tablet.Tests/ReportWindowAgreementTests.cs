using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The report and the window describe the same run. They disagreed once: the summary said "输出=虚拟数位板" while
/// the window said "VMulti 虚拟笔", because one read the configured backend and the other the effective one - and it
/// said "前台未知" next to a foreground name the window was already showing.
/// </summary>
public class ReportWindowAgreementTests
{
    private static string ReportSource()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App", "ReportServices.cs"));
    }

    private static string WindowSource()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
    }

    [Fact]
    public void TheSummaryDescribesTheBackendActuallyInUse()
    {
        var source = ReportSource();

        var start = source.IndexOf("summary = ReportSummary.Build(", StringComparison.Ordinal);
        Assert.True(start > 0, "the summary call was not found");

        var body = source.Substring(start, Math.Min(400, source.Length - start));

        Assert.Contains("EffectiveBackend", body, StringComparison.Ordinal);
        Assert.DoesNotContain("runtime.OutputBackend", body);
    }

    [Fact]
    public void TheReportFallsBackToTheLastExternalProgram()
    {
        var source = WindowSource();

        // the window shows "设置窗口在前台 · 上一个程序：X"; the report must not say "前台未知" in that state
        Assert.Contains("_foregroundApplication ?? _lastExternalForegroundApplication", source, StringComparison.Ordinal);
    }
}
