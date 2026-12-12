using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The diagnostics page already told users when the output was not connected; the report did not, so nothing could
/// check it. These pin the verdict that closes that gap.
/// </summary>
public class OutputConnectionTests
{
    private static DiagnosticFacts Facts(bool capturing, bool connected, bool testListening = false) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        OutputBackend = "vmulti",
        ActivationMode = "Whitelist",
        Capturing = capturing,
        TestListening = testListening,
        OutputConnected = connected
    };

    [Fact]
    public void CapturingWithoutAnOutputIsCalledOut()
    {
        var finding = Assert.Single(
            DiagnosticAnalyzer.Analyze(Facts(capturing: true, connected: false)),
            f => f.Code == "output-not-connected");

        Assert.Equal(DiagnosticAnalyzer.Medium, finding.Severity);
    }

    [Fact]
    public void AListenOnlySessionWithoutAnOutputStaysQuiet()
    {
        // A touch test never writes a pen, so a missing output is not a problem there.
        var findings = DiagnosticAnalyzer.Analyze(Facts(capturing: true, connected: false, testListening: true));

        Assert.DoesNotContain(findings, f => f.Code == "output-not-connected");
    }

    [Fact]
    public void AConnectedOutputProducesNoSuchVerdict()
    {
        var findings = DiagnosticAnalyzer.Analyze(Facts(capturing: true, connected: true));

        Assert.DoesNotContain(findings, f => f.Code == "output-not-connected");
    }
}
