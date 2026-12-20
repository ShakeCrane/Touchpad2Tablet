namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The one line the tray icon shows on hover.
///
/// It used to be the constant "Touchpad2Tablet", which is the one thing the player already knows: they are
/// hovering the icon. What they cannot see without opening the window is whether the pen is currently being
/// produced, paused, or never started.
/// </summary>
public static class TrayTooltip
{
    /// <summary>WinForms keeps the shell's tooltip short; staying under this avoids silent truncation.</summary>
    public const int MaxLength = 60;

    public static string Build(bool capturing, bool emergencyPaused, bool outputConnected, string? foreground,
        bool deviceRemoved = false)
    {
        // A detached pad is the one state where "未在采集" reads as a setting rather than an accident.
        var state = deviceRemoved
            ? L10n.T("触摸板已断开")
            : !capturing
                ? L10n.T("未在采集")
            : emergencyPaused
                ? L10n.T("已暂停（Ctrl+Alt+F12 恢复）")
                : outputConnected ? L10n.T("工作中") : L10n.T("仅预览（无笔输出）");

        var text = "Touchpad2Tablet · " + state;

        if (foreground is { Length: > 0 } app)
            text += " · " + app;

        return text.Length <= MaxLength ? text : text[..(MaxLength - 1)] + "…";
    }
}
