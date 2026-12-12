namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// A stroke can contain a single empty frame (or a single multi-touch frame) that does not mean "the player
/// lifted". Lifting the pen immediately there costs a real click in touch-clicks mode and splits the stroke in two.
///
/// So the lift waits a moment for a contact to come back. The wait only applies in touch-clicks mode: in move-only
/// mode an up/down pair is harmless, and delaying a lift there would only add latency to the one thing the player
/// is timing.
/// </summary>
public static class LiftDebounce
{
    /// <summary>How long a lift waits for the contact to come back. Two frames at 120 Hz fit inside this.</summary>
    public const int ConfirmationMilliseconds = 15;

    /// <summary>Whether a lift should wait at all.</summary>
    public static bool Applies(bool tipDownOnContact) => tipDownOnContact;

    /// <summary>True once the confirmation window has passed without the contact returning.</summary>
    public static bool Confirmed(long deferredAtTick, long nowTick) =>
        deferredAtTick != long.MinValue && nowTick - deferredAtTick >= ConfirmationMilliseconds;
}
