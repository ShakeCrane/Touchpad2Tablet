using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "The mouse filter is not installed" was accurate but useless: it never said the pen still works or what to do
/// about it. A user reading that line has no way to tell "broken" from "one feature missing".
/// </summary>
public class MouseFilterMessageTests
{
    private static DiagnosticFacts Facts(bool gateAvailable) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        ActivationMode = "Whitelist",
        OutputBackend = "tablet",
        OutputConnected = true,
        Capturing = true,
        GateAvailable = gateAvailable
    };

    [Fact]
    public void TheMissingFilterSaysInputStillWorksAndWhatToDo()
    {
        var finding = Assert.Single(
            DiagnosticAnalyzer.Analyze(Facts(gateAvailable: false)),
            f => f.Code == "no-mouse-filter");

        Assert.Contains("仍然可用", finding.Message);
        Assert.Contains("高级设置", finding.Message);
        Assert.Contains("放行", finding.Message);
    }

    [Fact]
    public void WithTheFilterRunningThereIsNothingToSay()
    {
        Assert.DoesNotContain(
            DiagnosticAnalyzer.Analyze(Facts(gateAvailable: true)),
            f => f.Code == "no-mouse-filter");
    }
}
