using System;

namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// A precision touchpad has no hover state: when its frames stop arriving mid-contact, nothing tells the pen to
/// lift. The rule lives here so the boundary can be tested - "one second" is a promise the tests can hold the code
/// to, while an inline comparison in the window is only a claim.
/// </summary>
public static class StaleContact
{
    /// <summary>How long a contact may sit without a frame before the pen is lifted anyway.</summary>
    public const int StaleMilliseconds = 1000;

    /// <summary>
    /// True once a contact that produced writes has gone quiet for <see cref="StaleMilliseconds"/>.
    /// A session that never wrote anything has nothing to lift, so it stays quiet.
    /// </summary>
    public static bool Due(long penWrites, long lastWriteTick, long nowTick) =>
        penWrites > 0 && nowTick - lastWriteTick >= StaleMilliseconds;
}
