using System;
using System.Collections.Generic;
using AsusTouchpad;
using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.Core.Input;

namespace Touchpad2Tablet.App;

/// <summary>What the report step produced, ready to show.</summary>
internal sealed record ReportAssembly(string Json, string FilePath, string Preview)
{
    public string StatusLine => L10n.T("诊断报告已生成并保存在本地：") + FilePath;
}

/// <summary>
/// Puts a diagnostic report together from facts that were already gathered.
///
/// The click handler used to hold this sequence inline: analyse, attach the window conclusion, take the two static
/// snapshots, generate, then build the preview. Each step is one line here, and the preview no longer risks drifting
/// from the file, because both come from the same call.
/// </summary>
internal static class DiagnosticReportAssembler
{
    public static ReportAssembly Assemble(
        AppSettings settings,
        IReadOnlyCollection<TouchpadDevice> devices,
        DiagnosticRuntime runtime,
        byte[]? firstRawReport,
        AsusTouchpad.ContactReport? contactReport,
        IReadOnlyList<DiagnosticFinding> verdict,
        DiagnosticDiagnoseSample? diagnose)
    {
        // One snapshot, taken once: the report describes this moment, not whatever the statics say later.
        var registration = RegistrationSnapshot.FromReceiver();
        var discovery = DiscoverySnapshot.Capture();

        var generated = DiagnosticReportService.Generate(settings, devices, runtime, firstRawReport,
            contactReport, verdict, diagnose, registration, discovery);

        return new ReportAssembly(generated.Json, generated.FilePath,
            VerdictText.Format(verdict) + Environment.NewLine + Environment.NewLine + generated.Json);
    }
}
