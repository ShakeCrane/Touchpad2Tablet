using System;
using System.Collections.Generic;
using System.Linq;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// One sentence at the top of a diagnostic report, saying what state the program was in.
///
/// A maintainer gets these as JSON from strangers. Reading the verdict array, the counters and the runtime block
/// together takes a minute each time; one line that states the situation makes the difference between "I can see
/// the problem" and "I have to reconstruct the situation first".
/// </summary>
public static class ReportSummary
{
    public static string Build(
        bool capturing,
        string? outputBackend,
        string? foregroundApplication,
        long frames,
        string status)
    {
        var backend = string.Equals(outputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
            ? "虚拟数位板"
            : "虚拟笔";

        var capture = capturing ? "正在采集" : "未在采集";

        var foreground = string.IsNullOrWhiteSpace(foregroundApplication)
            ? "前台未知"
            : "前台 " + foregroundApplication;

        var states = new List<string>
        {
            status switch
            {
                "ok" => "没有发现问题",
                "attention" => "有需要注意的地方",
                _ => "存在明确问题"
            },
            capture,
            foreground,
            "输出=" + backend,
            $"本次 {frames} 帧"
        };

        return string.Join("；", states);
    }
}
