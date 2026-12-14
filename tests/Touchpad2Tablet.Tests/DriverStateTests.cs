using System;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class DriverStateTests
{
    [Theory]
    [InlineData(true, true, "driver-unresponsive", "unresponsive")]
    [InlineData(false, false, "driver-missing", "missing")]
    public void DistinguishFailedDriverFromMissingClient(bool client, bool failed, string code, string detail)
    {
        var facts = new DiagnosticFacts { OutputBackend = "tablet", UsbIpClientFound = client,
            UsbIpUnresponsive = failed, DevicesAccepted = 1 };
        var results = DiagnosticAnalyzer.Analyze(facts);
        Assert.Contains(results, finding => finding.Code == code);
        Assert.DoesNotContain(results, finding => finding.Code == (failed ? "driver-missing" : "driver-unresponsive"));
        Assert.Contains("USB/IP=" + detail, Uri.UnescapeDataString(IssueDraft.Build(
            new Version(1, 18), 1, null, null, facts, false, false, IssueDraft.Diagnosis(facts))));
    }

    [Fact]
    public void OfferAutoSelectionOnlyIfThereIsAnotherCandidate()
    {
        var facts = new DiagnosticFacts { TestListening = true, Capturing = true, CaptureSeconds = 16,
            HandleMismatchDrops = 40, DevicesAccepted = 2 };
        static string? ActionFor(DiagnosticFacts f) =>
            Assert.Single(DiagnosticAnalyzer.Analyze(f), item => item.Code == "no-raw-reports").Action;
        Assert.Equal(Actions.AutoTouchpad, ActionFor(facts));
        Assert.Equal(Actions.OpenReport, ActionFor(facts with { DevicesAccepted = 1 }));
        Assert.Equal(Actions.OpenReport, ActionFor(facts with { AutomaticTouchpad = true }));
    }

    [Fact]
    public void ExplainDeviceSelectionOnlyWhenRelevant()
    {
        static string Draft(DiagnosticFacts facts) => Uri.UnescapeDataString(
            IssueDraft.Build(new Version(1, 19), 1, null, null, facts, false, false, null));
        var facts = new DiagnosticFacts { AutomaticTouchpad = true, DevicesAccepted = 2, DescriptorStatus = "ok" };
        Assert.Contains("source=auto", Draft(facts));
        Assert.Contains("descriptor=ok", Draft(facts));
        Assert.DoesNotContain("source=", Draft(facts with { DevicesAccepted = 1 }));
        Assert.DoesNotContain("descriptor=", Draft(facts with { PenWrites = 1 }));
        Assert.DoesNotContain("private", Draft(facts with { DescriptorStatus = "private" }));
    }

    [Fact]
    public void OnlyClassifyRejectionsWithoutCopyingFreeText()
    {
        var facts = new DiagnosticFacts { EnumerationRan = true, DevicesRejected = 28,
            FirstRejectionReason = "no complete contact slots private-device-name" };
        var issue = Uri.UnescapeDataString(IssueDraft.Build(new Version(1, 18), 1, null, null, facts,
            false, false, IssueDraft.Diagnosis(facts)));
        Assert.Contains("reason=incomplete-slots", issue);
        Assert.DoesNotContain("private-device-name", issue);
    }
}
