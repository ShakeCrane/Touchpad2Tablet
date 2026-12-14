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
