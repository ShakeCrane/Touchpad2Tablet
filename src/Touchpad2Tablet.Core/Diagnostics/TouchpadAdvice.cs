namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The instruction for "no usable touchpad".
///
/// Three surfaces say it - the card at the top of the first screen, the diagnostics verdict and the checklist - and
/// they used to name three different next steps ("确认它是精密触摸板" / "检查设备管理器" / nothing at all). A player
/// with no touchpad needs one sentence that says what to check first.
/// </summary>
public static class TouchpadAdvice
{
    /// <summary>What to check, in the order that actually resolves most cases.</summary>
    public static readonly string Check = L10n.T("确认这块板是精密触摸板（Precision Touchpad），并且在设备管理器里没有黄色感叹号。");

    /// <summary>The other half of the usual answer: another program may have taken it.</summary>
    public static readonly string Exclusive = L10n.T("如果它工作正常，可能被别的程序独占：关掉那个程序再点「刷新设备」。");

    /// <summary>Where to pick a different device by hand.</summary>
    public static readonly string ManualPick = L10n.T("也可以在「手感」页手动选一个设备。");
}
