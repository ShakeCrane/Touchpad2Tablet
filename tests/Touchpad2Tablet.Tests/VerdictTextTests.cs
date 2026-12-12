using System;
using System.Collections.Generic;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The verdict text is what a player pastes into an issue, and the report file name is what a supporter sorts by.
/// Both used to be formatted inline in the window, where nobody could check them without a screen.
/// </summary>
public class VerdictTextTests
{
    private static DiagnosticFinding Finding(string severity, string message) =>
        new(severity, "code", message);

    [Fact]
    public void EverySeverityGetsItsOwnMark()
    {
        var text = VerdictText.Format(new List<DiagnosticFinding>
        {
            Finding(DiagnosticAnalyzer.High, "high one"),
            Finding(DiagnosticAnalyzer.Medium, "medium one"),
            Finding(DiagnosticAnalyzer.Info, "info one")
        });

        Assert.Contains("[需处理] high one", text);
        Assert.Contains("[注意] medium one", text);
        Assert.Contains("[信息] info one", text);
    }

    [Fact]
    public void TheOrderIsKept()
    {
        var text = VerdictText.Format(new List<DiagnosticFinding>
        {
            Finding(DiagnosticAnalyzer.High, "first"),
            Finding(DiagnosticAnalyzer.Info, "second")
        });

        Assert.True(text.IndexOf("first", StringComparison.Ordinal) < text.IndexOf("second", StringComparison.Ordinal));
    }

    [Fact]
    public void AnEmptyListStillReadsAsAVerdict()
    {
        var text = VerdictText.Format(Array.Empty<DiagnosticFinding>());

        Assert.StartsWith("结论：", text);
    }

    [Fact]
    public void TheReportNameSortsChronologically()
    {
        var earlier = ReportFileName.For(new DateTimeOffset(2026, 12, 13, 6, 5, 9, TimeSpan.Zero));
        var later = ReportFileName.For(new DateTimeOffset(2026, 12, 13, 21, 40, 0, TimeSpan.Zero));

        // string order must equal time order, or a folder listing lies about which report is newest
        Assert.True(string.CompareOrdinal(earlier, later) < 0);
        Assert.StartsWith(ReportFileName.Prefix, earlier);
        Assert.EndsWith(ReportFileName.Extension, earlier);
    }

    [Fact]
    public void TheReportNameUsesUtcSoTwoMachinesAgree()
    {
        var utcNoon = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var shanghaiNoon = new DateTimeOffset(2026, 12, 13, 20, 0, 0, TimeSpan.FromHours(8));

        Assert.Equal(ReportFileName.For(utcNoon), ReportFileName.For(shanghaiNoon));
    }

    [Fact]
    public void TheNameHasNoLocaleDependentPieces()
    {
        var name = ReportFileName.For(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero));

        Assert.Equal("Touchpad2Tablet-diagnostic-20260102-030405.json", name);
        Assert.DoesNotContain("/", name);
        Assert.DoesNotContain(":", name);
    }
}
