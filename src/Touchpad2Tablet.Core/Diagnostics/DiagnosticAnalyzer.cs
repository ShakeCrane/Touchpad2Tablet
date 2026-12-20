using System;
using System.Collections.Generic;
using System.Linq;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// Everything the analyzer needs, flattened. Keeping it a plain record (no UI, no HID types) is what makes the
/// verdicts unit testable: the rules are the part that has to be right, and they can be wrong silently.
/// </summary>
public sealed record DiagnosticFacts
{
    // Both snapshots are absolute totals from the same open receiver.
    public DiagnosticFacts SinceGameSwitch(DiagnosticFacts start) => this with
    {
        CaptureSeconds = Math.Max(0, CaptureSeconds - start.CaptureSeconds),
        RawReports = Math.Max(0, RawReports - start.RawReports),
        FramesDecoded = Math.Max(0, FramesDecoded - start.FramesDecoded),
        FramesWithNoContacts = Math.Max(0, FramesWithNoContacts - start.FramesWithNoContacts),
        HandleMismatchDrops = Math.Max(0, HandleMismatchDrops - start.HandleMismatchDrops),
        NoMatchingSlots = Math.Max(0, NoMatchingSlots - start.NoMatchingSlots),
        NoContactCountValue = Math.Max(0, NoContactCountValue - start.NoContactCountValue),
        SlotValueMissing = Math.Max(0, SlotValueMissing - start.SlotValueMissing),
        DeclaredCountMismatches = Math.Max(0, DeclaredCountMismatches - start.DeclaredCountMismatches),
        PenWrites = Math.Max(0, PenWrites - start.PenWrites),
        UnchangedPenFrames = Math.Max(0, UnchangedPenFrames - start.UnchangedPenFrames),
        TabletQueueDrops = Math.Max(0, TabletQueueDrops - start.TabletQueueDrops),
        GateSuppressed = GateSuppressed < 0 ? -1 : Math.Max(0, GateSuppressed - Math.Max(0, start.GateSuppressed)),
        GateAwayFromPen = GateAwayFromPen < 0 ? -1 : Math.Max(0, GateAwayFromPen - Math.Max(0, start.GateAwayFromPen)),
        GatePromotedButtons = GatePromotedButtons < 0 ? -1 : Math.Max(0, GatePromotedButtons - Math.Max(0, start.GatePromotedButtons)),
        GateAtPen = GateAtPen < 0 ? -1 : Math.Max(0, GateAtPen - Math.Max(0, start.GateAtPen))
    };

    public string Game { get; init; } = "";
    public string Route { get; init; } = "";
    public Input.OutputFault OutputFailure { get; init; }
    // While waiting for an allowlisted game there is no active route.
    public Input.DriverNeeds? WaitingForGames { get; init; }
    public bool NeedsTablet => WaitingForGames?.Tablet ?? string.Equals(OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase);
    public bool NeedsPen => WaitingForGames?.Pen ?? (EffectiveBackend == "vmulti" || OutputBackend == "vmulti");
    public bool PenUnavailable => NeedsPen && !OutputConnected && PenDriver is "missing" or "conflict" or "unavailable";
    public string PenDriver { get; init; } = "";
    public bool AutomaticTouchpad { get; init; }
    public string? DescriptorStatus { get; init; }
    public int? ReportBytes { get; init; }
    public string DisplayRoute { get; init; } = "";
    public bool FollowsGameDisplay { get; init; }
    public bool TipEnabled { get; init; }
    public bool RegistrationAttempted { get; init; }
    public bool RegistrationSucceeded { get; init; }
    public int RegistrationWin32Error { get; init; }

    public bool Capturing { get; init; }

    /// <summary>Configured activation mode ("AlwaysOn" / "Whitelist" / "Blacklist" / "AlwaysOff").</summary>
    public string ActivationMode { get; init; } = "";
    public bool ServiceActive { get; init; }
    public bool TestListening { get; init; }
    public bool EmergencyPaused { get; init; }
    public string? ReceiverStartupError { get; init; }
    public string? LastInputError { get; init; }

    public int DevicesAccepted { get; init; }
    public int DevicesRejected { get; init; }
    public string? FirstRejectionReason { get; init; }

    public string OutputBackend { get; init; } = "";
    public bool VirtualTabletRunning { get; init; }
    public bool UsbIpClientFound { get; init; }
    public bool UsbIpUnresponsive { get; init; }

    /// <summary>How long the current capture session has been running, in seconds.</summary>
    public double CaptureSeconds { get; init; }

    public long RawReports { get; init; }
    public long FramesDecoded { get; init; }
    public long FramesWithNoContacts { get; init; }
    public long HandleMismatchDrops { get; init; }
    public long NoMatchingSlots { get; init; }
    public long NoContactCountValue { get; init; }
    public long SlotValueMissing { get; init; }
    public long DeclaredCountMismatches { get; init; }
    public long PenWrites { get; init; }
    public long UnchangedPenFrames { get; init; }
    public long TabletQueueDrops { get; init; }
    public bool HasConfidenceField { get; init; }

    public bool SampleStale { get; init; }
    /// <summary>Backend actually in use; empty means "same as the configured one".</summary>
    public string EffectiveBackend { get; init; } = "";

    public bool GateAvailable { get; init; }

    /// <summary>Filter counters. Every suppression should be attributable to a reason; a rule below checks it.</summary>
    public long GateSuppressed { get; init; }

    /// <summary>
    /// Whether the device list has been produced at all. Without this, "no touchpad" also fired during shutdown,
    /// when the list is empty simply because it was cleared - and sent people hunting the wrong problem.
    /// </summary>
    public bool EnumerationRan { get; init; }

    /// <summary>
    /// Whether the active backend has a live output (a VMulti handle or a mounted virtual tablet). The diagnostics
    /// page already told the user when this was false; the report could not, so nobody could check it.
    /// </summary>
    public bool OutputConnected { get; init; }

    /// <summary>The program in the foreground, so "the whitelist did not match" can name it.</summary>
    public string? ForegroundApplication { get; init; }

    /// <summary>
    /// Whether the current foreground program is allowed by the configured rules. Without it the whitelist branch
    /// had to guess, and its guess ("前台程序不在白名单里") was often wrong.
    /// </summary>
    public bool ForegroundMatchesRules { get; init; }

    /// <summary>
    /// True when this window is the one in front. It is the most common state while the player reads the screen, and
    /// describing it as "the foreground program is not whitelisted" is simply wrong.
    /// </summary>
    public bool ForegroundIsSelf { get; init; }

    /// <summary>False when another program already owns the emergency hotkey; input still works without it.</summary>
    public bool HotkeyAvailable { get; init; } = true;

    /// <summary>Win32 error from the failed hotkey registration, or 0.</summary>
    public int HotkeyError { get; init; }

    /// <summary>Displays the output has to span.</summary>
    public int MonitorCount { get; init; }

    /// <summary>
    /// The touchpad reported its own removal. The window already said so; the report could not, so a hot-plug
    /// problem looked like an unexplained silence.
    /// </summary>
    public bool DeviceRemoved { get; init; }
    public long GateAwayFromPen { get; init; }
    public long GatePromotedButtons { get; init; }
    public long GateAtPen { get; init; }
}

/// <summary>
/// One conclusion. <paramref name="Action"/> names the fix the window can offer as a button, so a verdict is
/// something the user can act on instead of a sentence to interpret.
/// </summary>
public sealed record DiagnosticFinding(string Severity, string Code, string Message, string? Action = null);

/// <summary>
/// Turns the collected facts into the short list of conclusions a reader actually needs. Ordered by severity,
/// so the first line of a report is the answer to "why does it not work".
/// </summary>
/// <summary>The fixes the window knows how to perform, named so the rules stay free of UI code.</summary>
public static class Actions
{
    public const string ResumeInput = "resume-input";
    public const string AutoTouchpad = "auto-touchpad";
    public const string RescanDevices = "rescan-devices";
    public const string StartTouchTest = "start-touch-test";
    public const string SwitchToTablet = "switch-to-tablet";
    public const string SwitchToVirtualPen = "switch-to-virtual-pen";
    public const string OpenReport = "open-report";

    /// <summary>The user just ran the observation window; the useful next step is to share its result.</summary>
    public const string CopyDiagnoseSummary = "copy-diagnose-summary";

    /// <summary>
    /// The button caption for an action, next to its id so the two can never drift. A verdict that says
    /// "点下面的按钮" is only useful when the button really has that name.
    /// </summary>
    /// <param name="driverInstalled">Only the tablet switch depends on it: it becomes "安装驱动并切换".</param>
    public static string? Label(string? action, bool driverInstalled = true) => action switch
    {
        ResumeInput => L10n.T("恢复输入"),
        AutoTouchpad => L10n.T("自动识别触摸板"),
        RescanDevices => L10n.T("重新扫描设备"),
        StartTouchTest => L10n.T("开始触点测试"),
        SwitchToTablet => driverInstalled ? L10n.T("切到虚拟数位板") : L10n.T("安装驱动并切换"),
        SwitchToVirtualPen => L10n.T("切回虚拟笔"),
        OpenReport => L10n.T("查看详细报告"),
        CopyDiagnoseSummary => L10n.T("复制这段结论"),
        _ => null
    };
}

public static class DiagnosticAnalyzer
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Info = "info";

    /// <summary>
    /// Which finding the first page shows: the first one that is worth interrupting the user for. The report keeps
    /// every finding, so this is the single place that decides what the "one line" is; keeping it out of the window
    /// makes the relationship testable ("the shown line is always one of the reported ones").
    /// </summary>
    /// <summary>
    /// The single word a reader (or a script) should look at first. The report always carries per-item verdicts, but
    /// once informational items exist, "no serious findings" is no longer visible without counting them by hand.
    /// </summary>
    public static string OverallStatus(IReadOnlyList<DiagnosticFinding> findings)
    {
        var worst = findings
            .Select(f => f.Severity)
            .DefaultIfEmpty(Info)
            .OrderByDescending(severity => severity switch
            {
                High => 2,
                Medium => 1,
                _ => 0
            })
            .First();

        return worst switch
        {
            High => "problem",
            Medium => "attention",
            _ => "healthy"
        };
    }

    public static DiagnosticFinding? TopForHint(IReadOnlyList<DiagnosticFinding> findings) =>
        findings.FirstOrDefault(f => f.Severity is High or Medium);

    public static IReadOnlyList<DiagnosticFinding> Analyze(DiagnosticFacts facts)
    {
        var findings = new List<DiagnosticFinding>();

        if (facts.RegistrationAttempted && !facts.RegistrationSucceeded)
        {
            findings.Add(new(High, "raw-input-registration-failed",
                L10n.F($"无法注册触摸板原始输入（系统错误码 {facts.RegistrationWin32Error}）：本机其它程序可能已独占，或会话权限不足。")));
        }
    // Only when output is actually being inhibited: a listen-only session writes no pen anyway, so saying
    // "mapping is paused" would send the user to press a button that changes nothing they can see.

        if (facts.EmergencyPaused && facts.Capturing && !facts.TestListening)
        {
            findings.Add(new(High, "emergency-paused",
                L10n.T("已暂停映射（Ctrl+Alt+F12）：触摸板回到系统原生行为，Touchpad2Tablet不输出笔。"), Actions.ResumeInput));
        }

        if (!string.IsNullOrEmpty(facts.ReceiverStartupError))
        {
            findings.Add(new(High, "receiver-start-failed",
                L10n.T("接收器启动失败：") + facts.ReceiverStartupError, Actions.RescanDevices));
        }

        if (!string.IsNullOrEmpty(facts.LastInputError))
        {
            findings.Add(new(High, "input-error", L10n.T("读取循环报错：") + facts.LastInputError));
        }

        if (!facts.Capturing && !facts.ServiceActive && !facts.TestListening)
        {
            // The message used to explain every idle state as "the foreground is not whitelisted", which is wrong
            // for "always off" (the user turned it off) and for a blacklist hit (the foreground is excluded).
            var mode = facts.ActivationMode ?? "";
            if (mode.Equals("AlwaysOff", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new(Info, "not-activated",
                    L10n.T("当前是「始终关闭」：这是设置里的选择，所以不会采集。要生效请在开始页切到白名单或始终开启。")));
            }
            else if (mode.Equals("Blacklist", StringComparison.OrdinalIgnoreCase))
            {
                findings.Add(new(Medium, "not-activated",
                    L10n.T("当前没有在采集：前台程序在黑名单里。把它从黑名单移除就会生效；")
                    + L10n.T("想先确认触点能不能进来，就点下面的按钮。"),
                    Actions.StartTouchTest));
            }
            else if (facts.ForegroundIsSelf)
            {
                // Looking at this window is not a fault: say why there is no capture, or the player reads it as one.
                findings.Add(new(Info, "not-activated",
                    L10n.T("当前没有在采集：前台是Touchpad2Tablet的窗口，按设计不采集。切到 osu! 就会开始；")
                    + L10n.T("想先确认触点能不能进来，就点下面的按钮。"),
                    Actions.StartTouchTest));
            }
            else if (string.IsNullOrEmpty(facts.ForegroundApplication))
            {
                // Nothing was read: a protected process, a locked desktop, or a switch that has not happened yet.
                // Claiming "not whitelisted" here was a guess, and the guess is what the player would act on.
                findings.Add(new(Info, "not-activated",
                    L10n.T("当前没有在采集，也没读到前台程序（受保护的程序或刚切换时可能这样）。")
                    + L10n.T("切到 osu! 就会开始；想先确认触点能不能进来，就点下面的按钮。"),
                    Actions.StartTouchTest));
            }
            else if (facts.ForegroundMatchesRules)
            {
                // Whitelisted and still not capturing: say that, instead of telling the player to add what is
                // already there.
                findings.Add(new(Medium, "not-activated",
                    L10n.T("当前没有在采集：前台程序已经在白名单里，但输出还没开始（切过去后要一两秒）。")
                    + L10n.T("一直不动就看这一页下面的其它结论。")));
            }
            else
            {
                findings.Add(new(Medium, "not-activated",
                    L10n.T("当前没有在采集：前台程序不在白名单里。打开游戏就会生效；想先确认触点能不能进来，就点下面的按钮。"),
                    Actions.StartTouchTest));
            }
        }

        if (facts.EnumerationRan && facts.DevicesAccepted == 0)
        {
            var reason = string.IsNullOrEmpty(facts.FirstRejectionReason)
                ? L10n.T("没有找到任何 Precision Touchpad。") + TouchpadAdvice.Check
                : L10n.T("没有可用的 Precision Touchpad：最近一次枚举里被拒的第一个原因是「") + L10n.T(facts.FirstRejectionReason)
                  + L10n.T("」。") + TouchpadAdvice.Check;
            findings.Add(new(High, "no-touchpad", reason + (facts.DevicesRejected > 0
                ? L10n.F($"（已排除 {facts.DevicesRejected} 个不匹配的设备项）")
                : ""), Actions.RescanDevices));
        }

        // A touchpad only reports while a finger is on it, so "no reports" means nothing until the session has
        // been running long enough for a finger to have been placed. Without this the summary accused a
        // perfectly healthy setup the moment a listen-only test started.
        if (facts.TestListening && facts.Capturing && facts.RawReports == 0 && facts.CaptureSeconds >= 15)
        {
            findings.Add(new(High, "no-raw-reports",
                facts.HandleMismatchDrops > 0
                    ? L10n.F($"触点测试已运行 {facts.CaptureSeconds:F0} 秒，收到的报告却都属于别的设备句柄")
                      + L10n.F($"（{facts.HandleMismatchDrops} 次丢弃）：选中的设备集合不是输出触点的那个。")
                    : L10n.F($"触点测试已运行 {facts.CaptureSeconds:F0} 秒，一个触点都没收到。")
                      + L10n.T("如果刚才手指确实在触摸板上，说明这个设备没有在报触点。"),
                facts.HandleMismatchDrops > 0 && facts.DevicesAccepted > 1 && !facts.AutomaticTouchpad
                    ? Actions.AutoTouchpad : Actions.OpenReport));
        }

        if (facts.RawReports > 0 && facts.FramesDecoded == 0)
        {
            var detail = facts.NoMatchingSlots > 0
                ? L10n.F($"报告里没有匹配的触点槽位（{facts.NoMatchingSlots} 次）")
                : facts.NoContactCountValue > 0
                    ? L10n.F($"读不出接触计数（{facts.NoContactCountValue} 次）")
                    : facts.SlotValueMissing > 0
                        ? L10n.F($"触点字段取值失败（{facts.SlotValueMissing} 次）")
                        : L10n.T("报告到达但解码没有产出");
            findings.Add(new(High, "decode-failed", L10n.T("收到报告但解不出触点：") + detail + L10n.T("。"), Actions.OpenReport));
        }
        else if (facts.TestListening
                 && facts.FramesDecoded > 0
                 && facts.FramesWithNoContacts == facts.FramesDecoded
                 && facts.PenWrites == 0
                 && facts.CaptureSeconds >= 15)
        {
            findings.Add(new(High, "never-in-contact",
                (facts.HasConfidenceField
                    ? L10n.F($"触点测试已运行 {facts.CaptureSeconds:F0} 秒，所有帧都被判为「没有触点在接触」：")
                      + L10n.T("该设备声明了 Confidence 位但可能从不置位。")
                    : L10n.F($"触点测试已运行 {facts.CaptureSeconds:F0} 秒，所有帧都被判为「没有触点在接触」：")
                      + L10n.T("设备的 Tip Switch 位可能没有按Touchpad2Tablet预期的方式上报。")),
                Actions.OpenReport));
        }

        if (facts.DeclaredCountMismatches > 0 && facts.FramesDecoded > 0)
        {
            findings.Add(new(Info, "count-mismatch",
                L10n.F($"设备的接触计数与实测触点不一致 {facts.DeclaredCountMismatches} 次（属正常现象，Touchpad2Tablet已不依赖该计数）。")));
        }

        if (facts.PenUnavailable)
        {
            switch (facts.PenDriver)
            {
                case "conflict":
                    findings.Add(new(High, "pen-conflict", L10n.T("检测到其他数位板驱动，已保留原驱动。虚拟笔不可用。")));
                    break;
                case "unavailable":
                    findings.Add(new(High, "pen-unavailable", L10n.T("虚拟笔驱动已安装但尚未就绪。请保存工作并重启电脑。")));
                    break;
                case "missing":
                    findings.Add(new(High, "pen-missing", L10n.T("缺少游戏所需的虚拟笔驱动。请在开始页安装。")));
                    break;
            }
        }

        if (facts.WaitingForGames is null && !facts.PenUnavailable
            && string.Equals(facts.OutputBackend, "vmulti", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new(Info, "vmulti-backend",
                L10n.T("当前用虚拟笔输出：osu!lazer 的 Tablet 设置不会生效，需要虚拟数位板。")
                + (facts.UsbIpUnresponsive ? L10n.T("（数位板驱动无响应，可一键修复）") : facts.UsbIpClientFound
                    ? L10n.T("（本机已具备驱动条件，可一键切换）")
                    : L10n.T("（还没装驱动，可以一键开始安装）")),
                // Offered in both cases: when the driver is missing the same button starts the install flow.
                Actions.SwitchToTablet));
        }
        else if (facts.NeedsTablet
                 && facts.UsbIpUnresponsive)
        {
            findings.Add(new(High, "driver-unresponsive",
                L10n.T("已安装的 USB/IP 驱动无响应，点击修复后重试。"), Actions.SwitchToTablet));
        }
        else if (facts.NeedsTablet
                 && !facts.UsbIpClientFound)
        {
            // A clean machine gets here: the default backend is the virtual tablet and nothing is installed yet.
            // The page already said "one step left"; the report has to say it too.
            findings.Add(new(High, "driver-missing",
                L10n.T("选了虚拟数位板，但本机没有 USB/IP 客户端驱动：") + DriverAdvice.Consequence
                + DriverAdvice.Install,
                Actions.SwitchToTablet));
        }
        else if (facts.Capturing
                 && facts.ServiceActive
                 && !facts.TestListening
                 && string.Equals(facts.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase)
                 && !facts.VirtualTabletRunning)
        {
            findings.Add(new(Medium, "tablet-not-mounted",
                L10n.T("输出方式选了虚拟数位板，但它此刻没有连上：游戏里不会出现 Tablet 设备。"), Actions.SwitchToVirtualPen));
        }

        // Capturing with nothing to write to: the session looks alive but no pen can move. The page said so, the
        // report stayed silent, so this state is now a verdict of its own.
        if (facts.Capturing && !facts.TestListening && !facts.OutputConnected)
        {
            findings.Add(new(Medium, "output-not-connected",
                L10n.T("在采集，但输出没有连上：笔不会动。点「刷新并重连」，或改用另一个输出方式。")));
        }

        // A device that vanished mid-session is a different problem from a device that never existed.
        if (facts.DeviceRemoved)
        {
            findings.Add(new(Medium, "device-disappeared",
                L10n.T("触摸板报告自己被拔掉/禁用了：输出已暂停，每 2 秒尝试重连。插回或重新启用后会自行恢复。")));
        }

        // A taken shortcut must be stated, otherwise the user presses F12 and nothing happens with no explanation.
        if (!facts.HotkeyAvailable)
        {
            var reason = facts.HotkeyError == 1409 ? L10n.T("被其他程序占用") : L10n.T("注册失败");
            findings.Add(new(Medium, "hotkey-unavailable",
                L10n.F($"Ctrl+Alt+F12 {reason}（系统错误码 {facts.HotkeyError}）。")
                + L10n.T("可在托盘菜单里暂停或恢复定位。程序会自动重试。"),
                Actions.OpenReport));
        }

        if (facts.SampleStale)
        {
            findings.Add(new(Medium, "stale-sample",
                L10n.T("这条数据是上一次运行留下的，不代表现在。")));
        }

        // The filter only matters for the virtual tablet backend, and only when input is actually being
        // produced: a listen-only test never writes a pen, so it has nothing to filter and must stay quiet.
        if (!facts.GateAvailable
            && facts.Capturing
            && !facts.TestListening
            && string.Equals(facts.OutputBackend, "tablet", StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new(Medium, "no-mouse-filter",
                FilterAdvice.Name + L10n.T("没有安装：") + FilterAdvice.Missing + FilterAdvice.Fix));
        }

        // A configured backend that is not the one in use must say so, or the report contradicts the profile and
        // the first page stays silent about a fallback that changes how input is delivered.
        if (!string.IsNullOrEmpty(facts.EffectiveBackend)
            && !string.Equals(facts.EffectiveBackend, facts.OutputBackend, StringComparison.OrdinalIgnoreCase))
        {
            findings.Add(new(Info, "backend-fallback",
                L10n.F($"配置的输出方式是「{facts.OutputBackend}」，当前实际使用「{facts.EffectiveBackend}」")
                + L10n.T("（临时降级，配置未被改写；恢复后会自动切回）。")));
        }

        // Integrity check on the filter's own bookkeeping: every suppression has a reason, so the reasons must add
        // up to the total. If they do not, something is being dropped that no rule accounts for - the one failure
        // mode a player feels as "my mouse stopped working" and no counter would otherwise show.
        if (facts.GateAvailable
            && facts.GateSuppressed > facts.GateAwayFromPen + facts.GatePromotedButtons)
        {
            var unexplained = facts.GateSuppressed - facts.GateAwayFromPen - facts.GatePromotedButtons;
            findings.Add(new(Medium, "gate-unexplained",
                L10n.F($"鼠标过滤拦下了 {facts.GateSuppressed} 条消息，但只有 ")
                + L10n.F($"{facts.GateAwayFromPen + facts.GatePromotedButtons} 条能对应到已知理由")
                + L10n.F($"（另有 {unexplained} 条来历不明）：可能存在会吞掉真实鼠标操作的路径。")));
        }

        if (findings.Count == 0)
        {
            findings.Add(new(Info, "healthy",
                facts.Capturing
                    ? L10n.T("没有发现问题：采集在运行，报告与触点都在正常流转。")
                    : L10n.T("没有发现异常；当前未在采集（未命中白名单或未开启测试）。")));
        }

        return findings
            .OrderBy(finding => finding.Severity switch { High => 0, Medium => 1, _ => 2 })
            .ToList();
    }
}
