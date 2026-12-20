namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// What one capture session actually did, in numbers a player can read.
///
/// "It feels laggy" is not something anyone can act on. "1.2 s of frames, longest gap 34 ms, three slow writes" is.
/// The numbers come from the frame path itself, so they describe the same run the player just played.
/// </summary>
public readonly record struct SessionStats(long Frames, long PenWrites, long SlowWrites, int LongestGapMs)
{
    public static SessionStats Empty => new(0, 0, 0, 0);

    /// <summary>One line for the diagnostics page and the report.</summary>
    public string Summarize()
    {
        if (Frames == 0 && PenWrites == 0)
            return L10n.T("本次会话还没有记录到帧。");

        var text = L10n.F($"本次 {Frames} 帧、写笔 {PenWrites} 次、最长间隔 {LongestGapMs} ms");

        return SlowWrites > 0
            ? text + L10n.F($"；其中 {SlowWrites} 次写笔超过 4 ms（笔会跟不上手指）")
            : text + L10n.T("；没有出现慢写笔。");
    }
}
