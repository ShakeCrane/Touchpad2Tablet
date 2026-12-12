using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A touchpad that reports its own removal used to change only the header text; the report stayed silent, so a
/// hot-plug problem looked like an unexplained silence. These pin the verdict that says it out loud.
/// </summary>
public class DeviceRemovalTests
{
    private static DiagnosticFacts Facts(bool removed) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        OutputBackend = "vmulti",
        ActivationMode = "Whitelist",
        OutputConnected = true,
        DeviceRemoved = removed
    };

    [Fact]
    public void ADeviceThatReportsItsOwnRemovalIsNamed()
    {
        var finding = Assert.Single(
            DiagnosticAnalyzer.Analyze(Facts(removed: true)),
            f => f.Code == "device-disappeared");

        Assert.Equal(DiagnosticAnalyzer.Medium, finding.Severity);
        Assert.Contains("重连", finding.Message);
    }

    [Fact]
    public void NoVerdictWhenTheDeviceIsStillThere()
    {
        Assert.DoesNotContain(
            DiagnosticAnalyzer.Analyze(Facts(removed: false)),
            f => f.Code == "device-disappeared");
    }
}
