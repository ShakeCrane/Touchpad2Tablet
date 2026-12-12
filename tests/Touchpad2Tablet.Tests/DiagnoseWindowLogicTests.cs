using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The observation window used to build its sentence and its verdict inline, so the three outcomes could only be
/// checked by clicking the button and reading the screen. These pin them.
/// </summary>
public class DiagnoseWindowLogicTests
{
    private static DiagnoseWindowOutcome Outcome(long frames, long withContact, int? reportLength = 40) =>
        new(frames, withContact, frames - withContact, withContact, 0, reportLength);

    [Fact]
    public void NoFramesAsksTheUserWhetherTheyActuallyTouched()
    {
        var (text, code, severity) = DiagnoseWindowLogic.Verdict(Outcome(0, 0));

        Assert.Equal("diagnose-no-frames", code);
        Assert.Equal(DiagnosticAnalyzer.High, severity);
        // the wording must not assume the finger was there
        Assert.Contains("如果", text);
    }

    [Fact]
    public void FramesWithoutAnyContactPointAtTheDeviceBits()
    {
        var (text, code, severity) = DiagnoseWindowLogic.Verdict(Outcome(300, 0, reportLength: 49));

        Assert.Equal("diagnose-no-contact", code);
        Assert.Equal(DiagnosticAnalyzer.High, severity);
        Assert.Contains("49", text);
    }

    [Fact]
    public void ContactsMeanTheLinkIsFine()
    {
        var (text, code, severity) = DiagnoseWindowLogic.Verdict(Outcome(300, 120));

        Assert.Equal("diagnose-link-ok", code);
        Assert.Equal(DiagnosticAnalyzer.Info, severity);
        Assert.Contains("120", text);
    }

    [Fact]
    public void TheSummaryIsFiveLinesWithoutPathsOrCoordinates()
    {
        var summary = DiagnoseWindowLogic.Summary(
            "1.2.3.4", "vmulti", "Whitelist", suspended: false,
            "HID-compliant touch pad [27C6:0F9A]", Outcome(300, 120), "verdict text");

        var lines = summary.Split(Environment.NewLine);
        Assert.Equal(5, lines.Length);
        Assert.StartsWith("Touchpad2Tablet 1.2.3.4", lines[0]);
        Assert.Contains("framesWithContact=120", lines[3]);
        Assert.Contains("empty=180", lines[3]);
        Assert.DoesNotContain(":\\", summary); // no absolute paths
    }

    [Fact]
    public void AMissingReportLengthIsSaidOutLoudRatherThanZero()
    {
        var summary = DiagnoseWindowLogic.Summary(
            "1.2.3.4", "tablet", "AlwaysOn", suspended: true,
            "device", Outcome(0, 0, reportLength: null), "verdict");

        Assert.Contains("reportLength=n/a", summary);
        Assert.Contains("suspended=True", summary);
    }
}
