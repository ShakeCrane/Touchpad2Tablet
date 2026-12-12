using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A machine that has never had the driver installed is the first thing a new user sees. The page said "one step
/// left" but the report stayed silent, so a report from such a machine looked like "nothing is wrong".
/// </summary>
public class DriverMissingTests
{
    private static DiagnosticFacts Facts(string backend, bool usbipFound) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 2,
        ActivationMode = "Whitelist",
        OutputBackend = backend,
        UsbIpClientFound = usbipFound,
        OutputConnected = false
    };

    [Fact]
    public void ChoosingTheTabletBackendWithoutADriverIsReported()
    {
        var finding = Assert.Single(
            DiagnosticAnalyzer.Analyze(Facts("tablet", usbipFound: false)),
            f => f.Code == "driver-missing");

        Assert.Equal(DiagnosticAnalyzer.High, finding.Severity);
        Assert.Contains("管理员", finding.Message);
    }

    [Fact]
    public void WithTheDriverPresentThereIsNothingToSay()
    {
        Assert.DoesNotContain(
            DiagnosticAnalyzer.Analyze(Facts("tablet", usbipFound: true)),
            f => f.Code == "driver-missing");
    }

    [Fact]
    public void TheVirtualPenBackendAlreadyExplainsItself()
    {
        // vmulti-backend carries its own wording, including "no driver yet"; a second verdict would repeat it
        var findings = DiagnosticAnalyzer.Analyze(Facts("vmulti", usbipFound: false));

        Assert.DoesNotContain(findings, f => f.Code == "driver-missing");
        Assert.Contains(findings, f => f.Code == "vmulti-backend");
    }
}
