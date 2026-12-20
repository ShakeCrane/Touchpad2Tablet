using System;
using System.Collections.Generic;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>What the observation window measured. Kept as data so the wording can be tested without a window.</summary>
public readonly record struct DiagnoseWindowOutcome(
    long Frames,
    long WithContact,
    long Empty,
    long Single,
    long Multi,
    int? ReportLength);

/// <summary>
/// The two things the observation window actually decides: what to say, and what verdict that corresponds to.
/// Both used to be written inline in the window, which meant the three outcomes could only be checked by hand.
/// </summary>
public static class DiagnoseWindowLogic
{
    public static (string Text, string Code, string Severity) Verdict(in DiagnoseWindowOutcome outcome)
    {
        if (outcome.Frames == 0)
        {
            // "No frames" only means something if the user actually touched the pad; the button says they did, but
            // the window is 30 seconds and people click and then wait.
            return (L10n.T("30 秒内没有收到任何帧。如果你刚才确实摸了触摸板，说明它没有在上报触点（不是游戏侧的问题）；")
                    + L10n.T("如果没摸，请再点一次，并在 30 秒内一直用手指在板上画圈。"),
                "diagnose-no-frames",
                DiagnosticAnalyzer.High);
        }

        if (outcome.WithContact == 0)
        {
            var length = outcome.ReportLength?.ToString() ?? "?";
            return (L10n.F($"30 秒内收到 {outcome.Frames} 帧（报告 {length} 字节），")
                    + L10n.T("但没有任何一帧带着触点：设备在报，只是 Tip/Confidence 位与预期不符。"),
                "diagnose-no-contact",
                DiagnosticAnalyzer.High);
        }

        return (L10n.F($"30 秒内收到 {outcome.Frames} 帧，其中 {outcome.WithContact} 帧带触点：")
                + L10n.T("输入链路正常，问题应在游戏侧（输出方式 / 映射 / 过滤）。"),
            "diagnose-link-ok",
            DiagnosticAnalyzer.Info);
    }

    /// <summary>
    /// A few lines a user can paste into an issue without exporting anything. No coordinates and no paths, like the
    /// rest of the app - see the privacy section of the report for the same rule.
    /// </summary>
    public static string Summary(
        string version,
        string backend,
        string mode,
        bool suspended,
        string device,
        in DiagnoseWindowOutcome outcome,
        string verdict)
    {
        var shape = $"empty={outcome.Empty} single={outcome.Single} multi={outcome.Multi}";
        var reportLength = outcome.ReportLength?.ToString() ?? "n/a";

        return string.Join(Environment.NewLine, new[]
        {
            $"Touchpad2Tablet {version}",
            $"backend={backend} mode={mode} suspended={suspended}",
            $"device={device}",
            $"30s window: frames={outcome.Frames} framesWithContact={outcome.WithContact} {shape} "
                + $"reportLength={reportLength}",
            $"verdict={verdict}"
        });
    }
}
