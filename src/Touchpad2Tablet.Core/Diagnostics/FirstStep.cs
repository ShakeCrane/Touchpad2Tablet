namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>What the first screen should tell a player to do next.</summary>
public sealed record FirstStepAdvice(string Sentence, string? ActionId, string? ActionLabel, bool Blocking);

/// <summary>
/// One place that decides "what is the next thing this player has to do".
///
/// The window used to answer that question three times: a driver box that looked only at the client path, a live
/// hint driven by the verdict ranking, and a first-run note refreshed on startup and device enumeration. They
/// disagreed with each other, so the screen could ask for a driver and, two lines lower, promise that opening the
/// game is enough. A player following the wrong one installs nothing and gets no pen.
/// </summary>
public static class FirstStep
{
    public static string LastGameHint(DiagnosticFacts last, bool estellaTablet)
    {
        if (!last.OutputConnected || last.OutputFailure != Input.OutputFault.None)
            return L10n.T("上次游戏的输出连接异常。请点下方「提交问题」，保留这次诊断信息。");
        if (last.PenWrites == 0)
            return last.RawReports == 0
                ? L10n.T("上次没收到触摸板数据。点「我摸了，但没反应」检查触摸板。")
                : L10n.T("收到触摸板数据，但未输出定位。请回到游戏，用单指再试一次。");
        if (!last.HotkeyAvailable)
            return L10n.T("快捷键暂不可用。请从托盘暂停或恢复，回到游戏后会自动重试。");
        if (last.Game == "estella" && last.EffectiveBackend == "vmulti")
        {
            if (!estellaTablet)
                return L10n.T("Estella 有触点但瞄不准？在游戏里开启内置数位板，再切回游戏。");
            if (last.Route == "fixed")
                return L10n.T("Estella 已开启内置数位板。请到「高级设置」选择自动跟随游戏。");
            if (last.Route == "override")
                return L10n.T("Estella 正在用虚拟笔。请到「游戏名单」选择 Estella，改回推荐的虚拟数位板。");
        }
        return L10n.T("上次已发送定位数据。若游戏里的光标仍不跟手，请点下方「提交问题」。");
    }

    public const string InstallDriver = "install-driver";
    public const string OpenAdvanced = "open-advanced";
    
    public const string RestoreOsu = "restore-osu";
    public const string AddYourGame = "add-your-game";
    public const string PickDevice = "pick-device";

    /// <summary>
    /// <paramref name="driverMissing"/> means the configured backend cannot work at all until the driver is
    /// installed, which outranks everything else: nothing the player does in a game will help before that.
    /// </summary>

    /// <summary>
    /// True only when the program in front is osu!stable, as far as it can be told.
    ///
    /// This used to answer yes for anything called <c>osu!</c> - and that is exactly what lazer's executable is called,
    /// so a lazer player who alt-tabbed back to the window was told, in a blocking card, to switch away from the one
    /// backend that works for them. When the difference cannot be seen, the answer is "not stable": a missing hint is
    /// much cheaper than a wrong instruction.
    /// </summary>
    public static bool IsStable(string? processName, string? executablePath = null, Input.OsuEditions? editions = null)
    {
        if (string.IsNullOrWhiteSpace(processName))
            return false;

        var name = processName.Trim();
        if (!name.Equals("osu!.exe", StringComparison.OrdinalIgnoreCase)
            && !name.Equals("osu!", StringComparison.OrdinalIgnoreCase))
            return false;

        // With no path there is no evidence of which game this is, and the two games share the executable name.
        if (string.IsNullOrWhiteSpace(executablePath))
            return false;

        return !(editions?.Find(executablePath) ?? Input.RecommendedSettings.IsLazerPath(executablePath));
    }

    public static FirstStepAdvice Choose(
        bool driverMissing,
        bool backendIsTablet,
        bool deviceSelected,
        bool enumerationRan,
        bool capturing,
        string? foregroundApplication,
        bool tipDownOnContact = true,
        bool foregroundMatchesRules = false,
        bool foregroundIsSelf = false,
        bool deviceRemoved = false,
        bool osuInWhitelist = true,
        string? foregroundPath = null,
        bool modeAllowsActivation = true,
        string? activationModeLabel = null,
        bool outputLive = true, Input.OsuEditions? editions = null)
    {
        // A detached pad outranks everything else: the rest of the advice assumes a pad that can report.
        if (deviceRemoved)
        {
            return new FirstStepAdvice(
                L10n.T("触摸板已经断开：插回去就行，程序每 2 秒自动重连，不用重启；也可以立刻点右边的「重新检查」重试。"),
                Actions.RescanDevices, L10n.T("重新检查"), Blocking: true);
        }

        // osu!stable cannot see the virtual tablet at all (it has no tablet support), and lazer is the only reason
        // that backend exists. Telling a stable player "it is working" is the worst possible answer, because the
        // program says so while the game does nothing.
        if (backendIsTablet && foregroundApplication is { } game && IsStable(game, foregroundPath, editions))
        {
            return new FirstStepAdvice(
                L10n.T("前台是 osu!stable，它不认虚拟数位板：现在笔有输出，但 stable 收不到。请到「高级设置」把输出方式选成")
                + L10n.T("「VMulti 虚拟笔」；虚拟数位板只有 lazer（或支持数位板的程序）才用得上。"),
                Actions.SwitchToVirtualPen, L10n.T("切到 VMulti 虚拟笔"), Blocking: true);
        }


        if (driverMissing)
        {
            return new FirstStepAdvice(
                backendIsTablet
                    ? L10n.T("先装驱动：") + DriverAdvice.Install + L10n.T("装完回来打开游戏就生效。")
                    : L10n.T("当前是虚拟笔，但它的驱动还没装：现在进游戏同样不会有笔。到「高级设置」里点「下载并安装 VMulti」（同样要一次管理员授权），安完回来就能用。"),
                backendIsTablet ? InstallDriver : OpenAdvanced,
                backendIsTablet ? L10n.T("安装驱动") : L10n.T("打开高级设置"),
                Blocking: true);
        }

        if (!enumerationRan)
            return new FirstStepAdvice(L10n.T("正在查找触摸板…"), null, null, Blocking: false);

        if (!deviceSelected)
            return new FirstStepAdvice(L10n.T("没有找到可用的 Precision Touchpad：") + TouchpadAdvice.Check + TouchpadAdvice.ManualPick,
                PickDevice, L10n.T("重新扫描"), Blocking: true);

        if (capturing && !outputLive)
        {
            // Reading the pad is not the same as writing to the game: when the output backend is not up, "it is
            // already outputting" is false, and the player is told to look at the wrong thing.
            return new FirstStepAdvice(
                L10n.T("触摸板在读，但笔没有输出：输出方式还没连上。到「高级设置」确认输出方式，")
                + L10n.T("或在「开始」页点「安装驱动」把驱动装好。"),
                OpenAdvanced, L10n.T("检查输出方式"), Blocking: true);
        }

        if (capturing)
        {
            // "Move only" is the right default for osu! - the pen aims, the keyboard hits - but a player who
            // expects to tap on the pad reads "the cursor moves and nothing clicks" as "this software is broken".
            return new FirstStepAdvice(
                tipDownOnContact
                    ? L10n.T("已经在输出：触摸板就是绝对坐标笔，单指接触会按下笔尖。")
                    : L10n.T("已经在输出：光标会跟着手指走，但不会按下笔尖——osu! 用键盘击打即可。")
                      + L10n.T("想让触摸也算点击，到「高级设置」勾选「单指接触时按下笔尖」。"),
                null,
                null,
                Blocking: false);
        }

        if (foregroundIsSelf)
        {
            // Whether switching to the game helps depends on the working timing; under "always off" or a blacklist it
            // does not happen at all. Saying "it will work" there was the same kind of guess as the whitelist one.
            if (!modeAllowsActivation)
            {
                var mode = activationModeLabel is { Length: > 0 } label ? label : L10n.T("现在这一档");
                return new FirstStepAdvice(
                    L10n.F($"现在不会自动工作：当前「工作时机」是「{mode}」。要让它只在 osu! 里工作时，")
                    + L10n.T("把「工作时机」改成「程序白名单」。"),
                    OpenAdvanced, L10n.T("改工作时机"), Blocking: true);
            }

            return new FirstStepAdvice(
                L10n.T("已经准备好了：现在切到 osu! 就会生效（osu! 已在白名单里）。你正看着这个窗口时，它按设计不采集。"),
                null, null, Blocking: false);
        }

        if (string.IsNullOrWhiteSpace(foregroundApplication))
        {
            // It used to claim "osu! is in the whitelist" without ever looking, and an edited list made that a lie.
            return osuInWhitelist
                ? new FirstStepAdvice(L10n.T("已经准备好了：打开 osu! 就会自动生效（osu! 已在白名单里）。"), null, null, Blocking: false)
                : new FirstStepAdvice(L10n.T("已经准备好了，但白名单里没有 osu!：打开游戏也不会生效。点「添加 osu!」补回游戏名单，")
                    + L10n.T("或到「开始」页手动添加。"), FirstStep.RestoreOsu, L10n.T("添加 osu!"), Blocking: true);
        }

        // Saying "不在白名单里" without asking was a guess. When the program really is whitelisted but no frames
        // flow yet, the honest sentence is "it should already be working - wait a moment, then look at the
        // diagnostics page", which points somewhere useful instead of telling the player to add what is there.
        if (foregroundMatchesRules)
        {
            return new FirstStepAdvice(
                L10n.F($"前台是 {foregroundApplication}，它已经在白名单里，但笔还没开始输出：切过去后要一两秒；")
                + L10n.T("如果一直不动，到「诊断」页看那一条结论。"),
                null, null, Blocking: false);
        }

        return new FirstStepAdvice(
            L10n.F($"已经准备好了，但当前前台是 {foregroundApplication}，不在白名单里。打开 osu! 就会生效；")
            + L10n.T("想让它在这个程序里也生效，就点「添加上一个前台程序」。"),
            AddYourGame, L10n.T("添加上一个前台程序"), Blocking: false);
    }
}
