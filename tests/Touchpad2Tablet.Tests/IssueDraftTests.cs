using System;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class IssueDraftTests
{
    [Fact]
    public void NoProfileOrDriverNeeded()
    {
        Assert.Contains("estella.exe", RecommendedSettings.Whitelist);
        var f = new DiagnosticFacts { OutputBackend = "tablet", ForegroundApplication = "secret",
            LastInputError = "secret", ReceiverStartupError = "secret", ActivationMode = "secret",
            EffectiveBackend = "secret", FirstRejectionReason = "secret" };
        var url = IssueDraft.Build(new Version(1,17), 26100, null, null, f, false, false, "secret&body=x");
        Assert.DoesNotContain("secret", url);
        Assert.Contains("USB/IP=missing", Uri.UnescapeDataString(url));
        Assert.DoesNotContain("frames=", url);
        Assert.True(url.Length < 1900);
    }

    [Fact]
    public void RepairAndLastCaptureAreExplicit()
    {
        var f = new DiagnosticFacts { OutputBackend = "tablet", EffectiveBackend = "vmulti",
            Capturing = true, RawReports = 234, FramesDecoded = 125, PenWrites = 60 };
        var url = IssueDraft.Build(new Version(1,17), 26100, 0x1234, 0x42, f, true, true, "decode-failed");
        var draft = Uri.UnescapeDataString(url);
        foreach (var value in new[] { "1234:0042", "decode-failed", "USB/IP=unresponsive", "Last capture",
            "tablet->vmulti", "raw=234", "frames=125", "writes=60" })
            Assert.Contains(value, draft);
    }
}
