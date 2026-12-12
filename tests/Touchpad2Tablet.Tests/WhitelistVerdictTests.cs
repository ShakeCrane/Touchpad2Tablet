using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "当前没有在采集：前台程序不在白名单里" was a guess: the analyser never asked. When the program really is
/// whitelisted, the verdict has to say something else - and it must not tell the player to add what is already there.
/// </summary>
public class WhitelistVerdictTests
{
    private static DiagnosticFacts Facts(bool matchesRules) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        ActivationMode = "Whitelist",
        OutputBackend = "vmulti",
        OutputConnected = true,
        Capturing = false,
        ForegroundApplication = "osu!.exe",
        ForegroundMatchesRules = matchesRules
    };

    [Fact]
    public void AWhitelistedForegroundIsNotCalledUnlisted()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(true)), f => f.Code == "not-activated");

        Assert.DoesNotContain("不在白名单里", finding.Message);
        Assert.Contains("已经在白名单里", finding.Message);
        // telling the player to add it again would be the wrong next step
        Assert.Null(finding.Action);
    }

    [Fact]
    public void AnUnlistedForegroundKeepsTheAddAdvice()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(false)), f => f.Code == "not-activated");

        Assert.Contains("不在白名单里", finding.Message);
        Assert.Equal(Actions.StartTouchTest, finding.Action);
    }
}
