using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Ctrl+Alt+F12 is a global hotkey, so another program can own it. That used to abort the whole receiver - no pen
/// at all because of a shortcut. Now it costs the shortcut only, and the report says so.
/// </summary>
public class HotkeyAvailabilityTests
{
    private static DiagnosticFacts Facts(bool hotkeyAvailable, int error = 0) => new()
    {
        EnumerationRan = true,
        DevicesAccepted = 1,
        ActivationMode = "Whitelist",
        OutputBackend = "vmulti",
        OutputConnected = true,
        HotkeyAvailable = hotkeyAvailable,
        HotkeyError = error
    };

    [Fact]
    public void ATakenShortcutIsExplained()
    {
        var finding = Assert.Single(
            DiagnosticAnalyzer.Analyze(Facts(hotkeyAvailable: false, error: 1409)),
            f => f.Code == "hotkey-unavailable");

        Assert.Equal(DiagnosticAnalyzer.Medium, finding.Severity);
        Assert.Contains("1409", finding.Message);
        Assert.Contains("托盘", finding.Message);
    }

    [Fact]
    public void OtherRegistrationErrorsAreNotClaimedToBeConflicts()
    {
        var finding = Assert.Single(DiagnosticAnalyzer.Analyze(Facts(false, 5)), f => f.Code == "hotkey-unavailable");
        Assert.DoesNotContain("占用", finding.Message);
        Assert.Contains("自动重试", finding.Message);
    }

    [Fact]
    public void NoVerdictWhenTheShortcutIsOurs()
    {
        Assert.DoesNotContain(
            DiagnosticAnalyzer.Analyze(Facts(hotkeyAvailable: true)),
            f => f.Code == "hotkey-unavailable");
    }

    [Fact]
    public void TheDefaultIsAvailable()
    {
        // a report from a version that never heard of this field must not look broken
        Assert.True(new DiagnosticFacts().HotkeyAvailable);
    }
}
