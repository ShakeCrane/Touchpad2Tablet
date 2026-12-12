namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The status line at the bottom of the window says what just happened ("输出范围已更新；…"). It is a report of an
/// event, not a permanent fact, so it has to go away - otherwise it follows the player from tab to tab and reads as
/// the current state long after it stopped being true.
/// </summary>
public static class FooterStatusLifetime
{
    /// <summary>How long an event message stays on screen.</summary>
    public const int Milliseconds = 8000;

    /// <summary>True when the text is old enough to clear.</summary>
    public static bool ShouldClear(string? text, long changedAtTick, long nowTick) =>
        !string.IsNullOrEmpty(text) && nowTick - changedAtTick >= Milliseconds;
}
