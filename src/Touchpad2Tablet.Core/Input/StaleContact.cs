namespace Touchpad2Tablet.Core.Input;

/// <summary>What the stale-contact watchdog wants done about a silence that has lasted a while.</summary>
public enum StaleContactAction
{
    /// <summary>Nothing: the contact is recent enough.</summary>
    None,

    /// <summary>Say it in the log, but keep the pen where it is.</summary>
    Note,

    /// <summary>Give up and lift the pen.</summary>
    Release
}

/// <summary>
/// A precision touchpad reports on change, not on a clock: a finger that rests still sends nothing at all. So
/// "no frames for a second" is the normal state of a player holding an aim, not evidence that the frame stream
/// died - lifting the pen there ends a click the player is still making (this really happened: the log of a normal
/// session contains seven "pen lifted" lines of exactly that kind).
///
/// The fix is two tiers: after a second, note it and keep the pen down; only a silence long enough to be
/// abandoned lifts it. Anything that proves the device is gone (removal, session suspend, capture stop) lifts
/// immediately elsewhere and does not wait for this rule.
/// </summary>
public static class StaleContact
{
    /// <summary>Silence after which the situation is worth a log line, but the pen stays down.</summary>
    public const int NoteMilliseconds = 1000;

    /// <summary>Silence after which the contact is treated as abandoned.</summary>
    public const int ReleaseMilliseconds = 30_000;

    /// <summary>
    /// Decides what to do about a silence of <paramref name="idleMilliseconds"/> since the last pen write.
    /// A session that never wrote anything has nothing to lift, so it stays quiet.
    /// </summary>
    public static StaleContactAction Decide(long penWrites, long idleMilliseconds)
    {
        if (penWrites <= 0)
            return StaleContactAction.None;

        if (idleMilliseconds >= ReleaseMilliseconds)
            return StaleContactAction.Release;

        return idleMilliseconds >= NoteMilliseconds ? StaleContactAction.Note : StaleContactAction.None;
    }

    /// <summary>Kept for the older single-threshold call sites: true only when the pen really has to go up.</summary>
    public static bool Due(long penWrites, long lastWriteTick, long nowTick) =>
        Decide(penWrites, nowTick - lastWriteTick) == StaleContactAction.Release;
}
