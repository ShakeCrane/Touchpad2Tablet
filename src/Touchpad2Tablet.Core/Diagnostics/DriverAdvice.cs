namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The instruction for "the driver is not installed".
///
/// Three surfaces say it: the card at the top of the first screen, the diagnostics verdict, and the checklist row.
/// They used to say it three slightly different ways ("点下面「安装驱动」" / "点下面的按钮装一次" / "回「开始」页点
/// 「安装驱动」"), which reads like three different instructions for the same button.
/// </summary>
public static class DriverAdvice
{
    /// <summary>What the player has to do. One sentence, one button name, one permission note.</summary>
    public static readonly string Install = L10n.T("点「安装驱动」装一次（需要一次管理员授权）。");

    /// <summary>What it costs to skip it.</summary>
    public static readonly string Consequence = L10n.T("现在不会有任何笔输出。");

    /// <summary>The alternative backend, named once so it is spelled the same everywhere.</summary>
    public static readonly string Alternative = L10n.T("或改用 VMulti 虚拟笔（同样要装一次驱动）。");
}
