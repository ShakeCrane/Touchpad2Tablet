using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The report goes to strangers who then send it back. One sentence stating what the program was doing saves the
/// reader from reconstructing the situation out of three sections.
/// </summary>
public class ReportSummaryTests
{
    [Fact]
    public void AHealthyCaptureSaysSoInOneLine()
    {
        var summary = ReportSummary.Build(capturing: true, "tablet", "osu!.exe", frames: 1234, "ok");

        Assert.Contains("没有发现问题", summary);
        Assert.Contains("正在采集", summary);
        Assert.Contains("osu!.exe", summary);
        Assert.Contains("虚拟数位板", summary);
        Assert.Contains("1234", summary);
    }

    [Fact]
    public void AFallbackBackendIsNamedPlainly()
    {
        Assert.Contains("虚拟笔", ReportSummary.Build(true, "vmulti", "osu!.exe", 10, "ok"));
    }

    [Fact]
    public void AnUnknownForegroundDoesNotBecomeAnEmptyGap()
    {
        var summary = ReportSummary.Build(false, "tablet", null, 0, "attention");

        Assert.Contains("前台未知", summary);
        Assert.Contains("未在采集", summary);
        Assert.Contains("需要注意", summary);
        Assert.DoesNotContain("；；", summary);
    }

    [Fact]
    public void ProblemStatusIsWordedAsAProblem()
    {
        Assert.Contains("存在明确问题", ReportSummary.Build(true, "tablet", "x.exe", 5, "problem"));
    }
}
