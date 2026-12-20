namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The name and the sentences for the mouse filter.
///
/// The same feature used to be called four different things in different places, and the
/// "it is not installed" sentence was written twice with different next steps. The checkbox
/// caption is the name; everything else composes from here.

public static class FilterAdvice
{
    /// <summary>The checkbox caption: the name players can actually find on screen.</summary>
    public static readonly string Name = L10n.T("过滤触摸板自身的相对鼠标移动");

    /// <summary>What goes wrong without it, and that the pen still works.</summary>
    public static readonly string Missing = L10n.T("现在触摸板的相对移动会和绝对笔抢光标。笔输入仍然可用。");

    /// <summary>The action: retry the install, and why it may have failed.</summary>
    public static readonly string Fix = L10n.T("到「高级设置」里重试安装；若被安全软件拦截，请先放行Touchpad2Tablet。");

    /// <summary>Why "not running yet" is not a problem when a session has not started.</summary>
    public static readonly string WillStart = L10n.T("已开启，会在开始采集时生效。");
}
