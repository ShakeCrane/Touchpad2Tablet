using System;
using System.Collections.Generic;
using System.Globalization;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The verdict list as the player sees it in the copy dialog: one marked line per conclusion.
/// Kept out of the window so the marks and the ordering can be checked without a screen.
/// </summary>
public static class VerdictText
{
    public static string Format(IReadOnlyList<DiagnosticFinding> findings)
    {
        var lines = new List<string> { L10n.T("结论：") };

        foreach (var finding in findings)
        {
            var mark = finding.Severity switch
            {
                DiagnosticAnalyzer.High => L10n.T("[需处理]"),
                DiagnosticAnalyzer.Medium => L10n.T("[注意]"),
                _ => L10n.T("[信息]")
            };

            lines.Add($"  {mark} {finding.Message}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}

/// <summary>
/// The report file name. It only ever gets sorted by name in a folder or an issue attachment, so the format has to
/// sort chronologically - which is exactly the kind of thing that breaks silently when the format string is edited.
/// </summary>
public static class ReportFileName
{
    public const string Prefix = "Touchpad2Tablet-diagnostic-";
    public const string Extension = ".json";

    public static string For(DateTimeOffset whenUtc) =>
        Prefix + whenUtc.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + Extension;
}
