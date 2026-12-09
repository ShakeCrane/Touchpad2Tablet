using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The verdict is the first thing a reader sees in a report, so a wrong rule is worse than no rule: it sends
/// someone hunting for the wrong problem. These tests pin the cases that actually happen in the field.
/// </summary>
public class DiagnosticAnalyzerTests
{
    private static DiagnosticFacts Healthy() => new()
    {
        RegistrationAttempted = true,
        RegistrationSucceeded = true,
        Capturing = true,
        ServiceActive = true,
        DevicesAccepted = 1,
        OutputBackend = "tablet",
        VirtualTabletRunning = true,
        UsbIpClientFound = true,
        RawReports = 100,
        FramesDecoded = 100,
        FramesWithNoContacts = 60,
        PenWrites = 40,
        GateAvailable = true
    };

    [Fact]
    public void AWorkingSetupIsReportedAsHealthy()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy());

        Assert.Single(findings);
        Assert.Equal("healthy", findings[0].Code);
    }

    [Fact]
    public void ARegistrationFailureIsTheFirstThingSaid()
    {
        var facts = Healthy() with { RegistrationSucceeded = false, RegistrationWin32Error = 87, RawReports = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Equal("raw-input-registration-failed", findings[0].Code);
        Assert.Contains("87", findings[0].Message);
    }

    [Fact]
    public void ReportsThatBelongToAnotherHandleAreNamed()
    {
        var facts = Healthy() with { RawReports = 0, HandleMismatchDrops = 42, FramesDecoded = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "no-raw-reports");
        Assert.Contains("42", finding.Message);
    }

    [Fact]
    public void ADecodeFailureNamesTheBranchThatStoppedIt()
    {
        var facts = Healthy() with { RawReports = 500, FramesDecoded = 0, NoContactCountValue = 500, PenWrites = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "decode-failed");
        Assert.Contains("接触计数", finding.Message);
    }

    [Fact]
    public void FramesThatNeverHoldAContactPointAtTheTipSwitchOrConfidenceBit()
    {
        var facts = Healthy() with { FramesWithNoContacts = 100, PenWrites = 0, HasConfidenceField = true };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "never-in-contact");
        Assert.Contains("Confidence", finding.Message);
    }

    [Fact]
    public void AutoStartThatDidNotActivateIsNotReportedAsHealthy()
    {
        var facts = Healthy() with { Capturing = false, ServiceActive = false, RawReports = 0, FramesDecoded = 0 };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Contains(findings, f => f.Code == "not-activated");
    }

    [Fact]
    public void AVirtualPenBackendIsFlaggedBecauseItCannotFeedTheTabletPage()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { OutputBackend = "vmulti", VirtualTabletRunning = false });

        Assert.Contains(findings, f => f.Code == "vmulti-backend");
    }

    [Fact]
    public void ABackendThatIsSelectedButNotMountedIsAMedium()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { VirtualTabletRunning = false });

        var finding = Assert.Single(findings, f => f.Code == "tablet-not-mounted");
        Assert.Equal(DiagnosticAnalyzer.Medium, finding.Severity);
    }

    [Fact]
    public void AMissingMouseFilterMattersOnlyWhileCapturing()
    {
        Assert.Contains(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false }),
            f => f.Code == "no-mouse-filter");

        Assert.DoesNotContain(DiagnosticAnalyzer.Analyze(Healthy() with { GateAvailable = false, Capturing = false }),
            f => f.Code == "no-mouse-filter");
    }

    [Fact]
    public void NoTouchpadIsNamedTogetherWithTheFirstRejectionReason()
    {
        var facts = Healthy() with
        {
            DevicesAccepted = 0,
            DevicesRejected = 21,
            FirstRejectionReason = "usage page/usage is not 0x0D/0x05",
            Capturing = false,
            RawReports = 0
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        var finding = Assert.Single(findings, f => f.Code == "no-touchpad");
        Assert.Contains("0x0D/0x05", finding.Message);
        Assert.Contains("21", finding.Message);
    }

    [Fact]
    public void CountMismatchesAreInformationalRatherThanAFault()
    {
        var findings = DiagnosticAnalyzer.Analyze(Healthy() with { DeclaredCountMismatches = 900 });

        var finding = Assert.Single(findings, f => f.Code == "count-mismatch");
        Assert.Equal(DiagnosticAnalyzer.Info, finding.Severity);
    }

    [Fact]
    public void HighFindingsComeBeforeMediumAndInfo()
    {
        var facts = Healthy() with
        {
            RegistrationSucceeded = false,
            RegistrationWin32Error = 5,
            SampleStale = true,
            DeclaredCountMismatches = 10
        };

        var findings = DiagnosticAnalyzer.Analyze(facts);

        Assert.Equal(DiagnosticAnalyzer.High, findings[0].Severity);
        Assert.Equal(findings.Count - 1, findings.Select(f => f.Severity).ToList().LastIndexOf(DiagnosticAnalyzer.Info));
    }
}
