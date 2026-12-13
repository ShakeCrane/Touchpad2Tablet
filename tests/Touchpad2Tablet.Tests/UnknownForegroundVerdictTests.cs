using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Running the installed build and reading the screen showed the report saying "前台程序不在白名单里" while the
/// foreground was simply unknown. That is the same mistake as before in a new place: an assertion without evidence.
/// </summary>
public class UnknownForegroundVerdictTests
{
    private static DiagnosticFacts Facts(string? foreground, bool isSelf) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        ActivationMode = "Whitelist",
        OutputBackend = "tablet",
        OutputConnected = true,
        Capturing = false,
        ForegroundApplication = foreground,
        ForegroundIsSelf = isSelf,
        ForegroundMatchesRules = false
    };

    private static DiagnosticFinding Idle(DiagnosticFacts facts) =>
        Assert.Single(DiagnosticAnalyzer.Analyze(facts), f => f.Code == "not-activated");

    [Fact]
    public void AnUnknownForegroundIsNotCalledUnlisted()
    {
        var finding = Idle(Facts(null, isSelf: false));

        Assert.DoesNotContain("不在白名单里", finding.Message);
        Assert.Contains("没读到前台程序", finding.Message);
    }

    [Fact]
    public void AnUnknownForegroundIsNotAWarning()
    {
        // there is nothing for the player to fix here
        Assert.Equal(DiagnosticAnalyzer.Info, Idle(Facts(null, isSelf: false)).Severity);
    }

    [Fact]
    public void OurOwnWindowIsStillItsOwnCase()
    {
        var finding = Idle(Facts(null, isSelf: true));

        Assert.Contains("Touchpad2Tablet的窗口", finding.Message);
        Assert.DoesNotContain("没读到前台程序", finding.Message);
    }

    [Fact]
    public void ARealProgramIsStillComparedAgainstTheList()
    {
        var finding = Idle(Facts("somegame.exe", isSelf: false));

        Assert.Contains("不在白名单里", finding.Message);
    }
}
