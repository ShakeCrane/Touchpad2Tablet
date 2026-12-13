using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Found by running the installed build and reading the screen: while the player looks at this window, the verdict
/// said "前台程序不在白名单里". That is the most common moment in the whole program, and the sentence was wrong.
/// </summary>
public class SelfForegroundVerdictTests
{
    private static DiagnosticFacts Facts(bool isSelf, bool matchesRules) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        ActivationMode = "Whitelist",
        OutputBackend = "tablet",
        OutputConnected = true,
        Capturing = false,
        ForegroundApplication = null,
        ForegroundIsSelf = isSelf,
        ForegroundMatchesRules = matchesRules
    };

    [Fact]
    public void LookingAtTheWindowIsExplainedAsByDesign()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(true, false)), f => f.Code == "not-activated");

        Assert.Contains("Touchpad2Tablet的窗口", finding.Message);
        Assert.Contains("按设计不采集", finding.Message);
        Assert.DoesNotContain("不在白名单里", finding.Message);
    }

    [Fact]
    public void LookingAtTheWindowIsNotAProblem()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(true, false)), f => f.Code == "not-activated");

        // a notice, not a warning: nothing is wrong
        Assert.Equal(DiagnosticAnalyzer.Info, finding.Severity);
    }

    [Fact]
    public void ItStillOffersTheTouchTestSoThePlayerCanCheckSomething()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(true, false)), f => f.Code == "not-activated");

        Assert.Equal(Actions.StartTouchTest, finding.Action);
    }

    [Fact]
    public void AnotherProgramIsStillDescribedAsAnotherProgram()
    {
        var facts = Facts(false, false) with { ForegroundApplication = "somegame.exe" };
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(facts), f => f.Code == "not-activated");

        Assert.Contains("不在白名单里", finding.Message);
        Assert.DoesNotContain("Touchpad2Tablet的窗口", finding.Message);
    }
}
