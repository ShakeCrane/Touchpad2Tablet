using System.Collections.Generic;
using Touchpad2Tablet.Core.Input;
using System.Linq;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>One line of the diagnostics checklist: 0 = fine, 1 = worth knowing, 2 = needs attention.</summary>
public readonly record struct ChecklistRow(int Level, string Text);

/// <summary>Everything the checklist needs to know, gathered by the window once per refresh.</summary>
public sealed record ChecklistFacts
{
    public string? SelectedDeviceName { get; init; }
    public int DeviceCount { get; init; }

    /// <summary>The pad disappeared while it was being read (unplugged, or the driver restarted).</summary>
    public bool DeviceRemoved { get; init; }

    /// <summary>osu!stable is in front; the tablet backend cannot reach it.</summary>
    public bool ForegroundIsStable { get; init; }

    public bool BackendIsTablet { get; init; }
    public bool DriverInstalled { get; init; } = true;
    public bool TabletRunning { get; init; }
    public bool VMultiConnected { get; init; }

    public bool ServiceActive { get; init; }
    public long Frames { get; init; }
    public long PenWrites { get; init; }
    public long SlowWrites { get; init; }
    public long SingleFrames { get; init; }
    public long MultiFrames { get; init; }
    public int LongestGapMs { get; init; }

    public string ActivationMode { get; init; } = ActivationPolicy.Whitelist;
    public string ActivationModeLabel { get; init; } = "";
    public int WhitelistCount { get; init; }

    public string? OutputMonitorMode { get; init; }
    public int MonitorCount { get; init; }

    public bool TipDownOnContact { get; init; }
    public bool SuppressNativeMouseMove { get; init; }
    public bool FilterRunning { get; init; }
    public bool ReceiverAlive { get; init; }

    public double AreaWidth { get; init; } = 100;
    public double AreaHeight { get; init; } = 100;
    public double RotationDegrees { get; init; }

    public bool TestListening { get; init; }
    public bool OutputLive { get; init; }

    /// <summary>Name of another physical tablet that would compete inside lazer, when one was found.</summary>
    public string? ForeignPen { get; init; }
}

/// <summary>
/// The checklist text.
///
/// It lived inside the window, which meant 190 lines of player-facing sentences could only be checked by reading them
/// on screen. As a pure function every rule is a test, and the window keeps only the layout.
/// </summary>
public static class ChecklistComposer
{
    public static IReadOnlyList<ChecklistRow> Compose(ChecklistFacts facts)
    {
        var rows = new List<ChecklistRow>();

        // 1. Device
        if (facts.DeviceRemoved)
        {
            rows.Add(new ChecklistRow(2, L10n.T("触摸板已经断开：插回去就行，程序每 2 秒自动重连；")
                + L10n.T("也可以点「重新检查」立刻重试。")));
        }
        else if (facts.SelectedDeviceName is { } deviceName)
        {
            rows.Add(new ChecklistRow(0, facts.DeviceCount > 1
                ? L10n.F($"已选择「{deviceName}」（共发现 {facts.DeviceCount} 个触摸板，可在「手感」页切换）")
                : L10n.F($"已选择「{deviceName}」")));
        }
        else if (facts.DeviceCount == 0)
        {
            rows.Add(new ChecklistRow(2, L10n.T("没有发现可读取的 Precision Touchpad：")
                + TouchpadAdvice.Check + TouchpadAdvice.Exclusive));
        }
        else
        {
            rows.Add(new ChecklistRow(2, L10n.F($"发现 {facts.DeviceCount} 个触摸板但都没有选中，请到「手感」页选择一个。")));
        }

        var mode = ActivationPolicy.Normalize(facts.ActivationMode);

        // 2. Output backend
        if (facts.BackendIsTablet && facts.ForegroundIsStable)
        {
            // A green "it is outputting" next to a game that cannot receive it is the single most misleading
            // thing this list could say.
            rows.Add(new ChecklistRow(2, L10n.T("前台是 osu!stable，它不认虚拟数位板：笔有输出但游戏收不到。")
                + L10n.T("到「高级设置」把输出方式换成「VMulti 虚拟笔」。")));
        }
        else if (facts.BackendIsTablet)
        {
            if (!facts.DriverInstalled)
            {
                rows.Add(new ChecklistRow(2, L10n.T("已选虚拟数位板，但还没装驱动：回「开始」页")
                    + DriverAdvice.Install + DriverAdvice.Alternative));
            }
            else if (facts.TabletRunning)
            {
                rows.Add(new ChecklistRow(0, L10n.T("虚拟数位板已连上，lazer 的 Tablet 设置可用。")));
            }
            else if (mode == ActivationPolicy.Whitelist)
            {
                rows.Add(new ChecklistRow(1,
                    L10n.T("虚拟数位板还没连上：它只在白名单里的程序（例如 osu!.exe）处于前台时连上。")));
            }
            else if (mode == ActivationPolicy.AlwaysOn)
            {
                rows.Add(new ChecklistRow(1,
                    L10n.T("虚拟数位板还没连上，而当前模式是「总是开启」，它本该已经挂上：到「诊断」页看驱动那一条。")));
            }
            else
            {
                rows.Add(new ChecklistRow(1,
                    L10n.T("虚拟数位板还没连上，当前模式不会因为前台程序而暂停：到「诊断」页看驱动那一条。")));
            }
        }
        else if (facts.VMultiConnected)
        {
            rows.Add(new ChecklistRow(0, L10n.T("VMulti 虚拟笔已连接。")));
        }
        else
        {
            rows.Add(new ChecklistRow(2,
                L10n.T("没有连上兼容的 VMulti 虚拟笔：点「高级设置」里的「刷新并重连」，或改用虚拟数位板。")));
        }

        // 3. This session's numbers: "it feels laggy" is not something anyone can act on.
        if (facts.ServiceActive && (facts.PenWrites > 0 || facts.SlowWrites > 0))
        {
            var stats = new SessionStats(facts.SingleFrames + facts.MultiFrames, facts.PenWrites,
                facts.SlowWrites, facts.LongestGapMs);

            rows.Add(new ChecklistRow(stats.SlowWrites == 0 ? 0 : 1, stats.Summarize()));
        }

        // 4. Activation mode
        if (mode == ActivationPolicy.AlwaysOff)
            rows.Add(new ChecklistRow(2, L10n.T("运行模式是「总是关闭」：软件不会输出任何笔输入。")));
        else if (mode == ActivationPolicy.Whitelist && facts.WhitelistCount == 0)
            rows.Add(new ChecklistRow(2, L10n.T("白名单是空的：任何程序都不会触发输出，请添加游戏或改用「总是开启」。")));
        else if (mode == ActivationPolicy.AlwaysOn)
            rows.Add(new ChecklistRow(1,
                L10n.T("运行模式是「总是开启」：桌面上的任何程序都会收到笔输入，菜单里移动可能变成拖拽。")));
        else
            rows.Add(new ChecklistRow(0, L10n.F($"运行模式：{facts.ActivationModeLabel}，只在命中前台程序时输出。")));

        // 5. Multi-monitor: an "all displays" range stretches the aim across every screen
        if (facts.OutputMonitorMode is null or "all"
            || facts.OutputMonitorMode.Equals("all", System.StringComparison.OrdinalIgnoreCase))
        {
            if (facts.MonitorCount > 1 && !facts.BackendIsTablet)
            {
                rows.Add(new ChecklistRow(1,
                    L10n.F($"接了 {facts.MonitorCount} 块显示器，当前输出范围是「整个虚拟桌面」：笔会横跨全部屏幕，")
                    + L10n.T("瞄准范围被拉伸。如果只在其中一块上游戏，请在「高级设置 → 输出范围」里选定那一块。")));
            }
        }

        // 6. Click behaviour
        rows.Add(facts.TipDownOnContact
            ? new ChecklistRow(0, L10n.T("点击方式：单指接触即点击（按下笔尖）。"))
            : new ChecklistRow(1,
                L10n.T("点击方式：仅移动，触摸不会点击。想用触摸板点按，请在「高级设置」勾选「单指接触时按下笔尖」。")));

        // 7. Native input filter
        if (facts.BackendIsTablet)
        {
            rows.Add(facts.FilterRunning
                ? new ChecklistRow(0, L10n.T("虚拟数位板是绝对笔，") + FilterAdvice.Name + L10n.T("正在运行：不会和它抢光标。"))
                : new ChecklistRow(facts.ReceiverAlive ? 2 : 1, facts.ReceiverAlive
                    ? L10n.T("虚拟数位板已选定，但没有装上") + FilterAdvice.Name + L10n.T("：") + FilterAdvice.Missing + FilterAdvice.Fix
                    : L10n.T("虚拟数位板是绝对笔，") + FilterAdvice.Name + L10n.T("会在开始采集时自动启用。")));
        }
        else
        {
            rows.Add(facts.SuppressNativeMouseMove
                ? new ChecklistRow(0, facts.FilterRunning
                    ? FilterAdvice.Name + L10n.T("已生效，避免和绝对笔互相拉扯。")
                    : FilterAdvice.WillStart)
                : new ChecklistRow(1, L10n.T("没有勾选「") + FilterAdvice.Name + L10n.T("」：指针可能被两路输入同时推动，建议打开。")));
        }

        // 8. Area
        var kept = facts.AreaWidth / 100d * facts.AreaHeight / 100d;
        if (kept < 0.3)
        {
            rows.Add(new ChecklistRow(1, L10n.F($"保留的映射区域只有整块触摸板的 {kept * 100:F0}%：")
                + L10n.T("如果指针够不到屏幕边缘，请调大区域或按「铺满」。")));
        }
        else if (facts.RotationDegrees != 0)
        {
            rows.Add(new ChecklistRow(0, L10n.F($"映射区域已旋转 {facts.RotationDegrees:F0}°。")));
        }

        // 9. Live input evidence
        if (!facts.ReceiverAlive)
        {
            rows.Add(new ChecklistRow(1,
                L10n.T("当前没有在监听触摸板（未激活）。把游戏窗口切到前台，或临时改成「总是开启」即可看到实时触点。")));
        }
        else if (facts.Frames == 0)
        {
            rows.Add(new ChecklistRow(1, L10n.T("监听已启动，但还没收到触点：把手指放到触摸板上移动一下。")));
        }
        else if (facts.TestListening && !facts.OutputLive)
        {
            rows.Add(new ChecklistRow(0, L10n.F($"触点测试中：已收到 {facts.Frames} 帧触点（本次测试不输出笔）。")));
        }
        else if (facts.PenWrites == 0)
        {
            rows.Add(new ChecklistRow(1,
                L10n.F($"收到 {facts.Frames} 帧触点但没有输出笔：多半是多指接触（会被立即抬笔），请用单指。")));
        }
        else
        {
            rows.Add(new ChecklistRow(0, L10n.F($"正在输出：{facts.Frames} 帧触点 / {facts.PenWrites} 次笔写入。")));
        }

        // 10. Another physical tablet competes with the virtual one inside lazer
        if (facts.BackendIsTablet && facts.ForeignPen is { } foreign)
        {
            rows.Add(new ChecklistRow(1, L10n.F($"检测到外接数位板（{foreign}）：lazer 的内嵌 OTD 会优先使用它，")
                + L10n.T("想在游戏里用虚拟数位板请先拔掉外接板。")));
        }

        return rows;
    }

    /// <summary>One line above the rows, so the reader sees the shape before the detail.</summary>
    public static string Summary(IReadOnlyList<ChecklistRow> rows)
    {
        var problems = rows.Count(row => row.Level == 2);
        var notes = rows.Count(row => row.Level == 1);

        if (problems > 0)
            return L10n.F($"有 {problems} 项需要处理，") + (notes > 0 ? L10n.F($"另有 {notes} 项提示。") : L10n.T("其余正常。"));

        return notes > 0 ? L10n.F($"输入正常，有 {notes} 项提示供参考。") : L10n.T("输入正常：设备、输出与模式都匹配。");
    }
}
