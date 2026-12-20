using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// Explanations for the fields whose names are not obvious to whoever receives the report.
///
/// The report is read by people who did not write it - most often by whoever the player sent it to. "gateSuppressed"
/// means nothing on its own; the window calls the same thing "过滤", so a report full of unexplained names costs a
/// round trip every time.
/// </summary>
public static class ReportFieldNotes
{
    public static IReadOnlyDictionary<string, string> Notes { get; } = new Dictionary<string, string>
    {
        ["runtime.gateSuppressed"] = L10n.T("被鼠标过滤拦下的触摸板自身相对移动条数（避免与绝对笔抢光标）"),
        ["runtime.gatePassed"] = L10n.T("过滤放行的条数：远离笔尖、或来自实体鼠标的移动"),
        ["runtime.gateAwayFromPen"] = L10n.T("其中因为离笔尖太远而放行的条数"),
        ["runtime.gatePromotedButtons"] = L10n.T("其中因为是真实按键（左/右）而放行的条数"),
        ["runtime.gateAtPen"] = L10n.T("其中发生在笔尖位置的条数（这些才是需要被拦的）"),
        ["runtime.gateAvailable"] = L10n.T("鼠标过滤是否装上了；false 时触摸板的相对移动会与笔抢光标"),
    ["touchpads.slotsBeyondLimit"] = L10n.T("这份报告只看了一个报文里前 16 个接触槽：超过的部分没有被解码（真实触摸板不会这么多）"),
        ["runtime.effectiveBackend"] = L10n.T("实际在用的输出后端；与 settings.outputBackend 不同说明发生了临时降级"),
        ["runtime.penWrites"] = L10n.T("虚拟笔实际写入或虚拟数位板入队的定位报告数，不含重复跳过的报告"),
        ["runtime.slowPenWrites"] = L10n.T("写笔耗时超过 4 ms 的次数（笔跟不上手指时这里会增长）"),
        ["runtime.longestPenGapMs"] = L10n.T("相邻两次单指定位的最长间隔，位置不变的触点也计入"),
        ["settings.tipDownOnContact"] = L10n.T("true=单指接触就按下笔尖（触摸即点击）；false=只移动不点击（osu! 常用）"),
        ["settings.activationMode"] = "always-on / whitelist / blacklist / always-off",
        ["counts"] = L10n.T("按严重度统计的结论条数；high>0 表示有需要处理的问题")
    };
}
