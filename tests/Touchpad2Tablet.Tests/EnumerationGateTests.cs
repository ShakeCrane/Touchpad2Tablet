using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "No touchpad" used to fire during shutdown, when the list is empty because it was cleared rather than because
/// enumeration found nothing. That line went into the log and looked like a device problem.
/// </summary>
public class EnumerationGateTests
{
    [Fact]
    public void NoTouchpadIsNotClaimedBeforeEnumerationHasRun()
    {
        var facts = new DiagnosticFacts
        {
            DevicesAccepted = 0,
            EnumerationRan = false
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.DoesNotContain(findings, finding => finding.Code == "no-touchpad");
    }

    [Fact]
    public void NoTouchpadIsClaimedOnceEnumerationHasRunAndFoundNothing()
    {
        var facts = new DiagnosticFacts
        {
            DevicesAccepted = 0,
            EnumerationRan = true
        };

        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(facts), f => f.Code == "no-touchpad");
        Assert.Equal(DiagnosticAnalyzer.High, finding.Severity);
    }
}
