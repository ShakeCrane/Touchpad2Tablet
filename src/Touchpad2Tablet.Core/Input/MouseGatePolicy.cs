namespace Touchpad2Tablet.Core.Input;

/// <summary>Legacy mouse messages the source filter can act on.</summary>
public enum MouseGateMessage
{
    /// <summary>Any message the filter does not care about.</summary>
    Other,
    Move,
    LeftButtonDown,
    LeftButtonUp
}

/// <summary>One observed low-level mouse message, flattened so the decision can be unit tested.</summary>
public readonly record struct MouseGateInput(
    MouseGateMessage Message,
    int X,
    int Y,
    long ExtraInfo,
    bool Injected,
    bool PenInContact,
    int PenX,
    int PenY,
    bool PenOnlyMode,
    int PositionTolerance);

/// <summary>
/// The single decision the <see cref="NativeMouseGate"/> makes, extracted so it can be proven by
/// unit tests instead of by clicking around in a game. The rules follow measured Windows
/// behaviour (see docs/VIRTUAL-PEN-PROTOCOL.md §9):
///
///   * injected events are never touched (another tool's input is none of our business);
///   * nothing is filtered while the pen is not in contact;
///   * real mouse buttons are never swallowed, so a physical mouse keeps working while a finger
///     is on the touchpad;
///   * only a pen-promoted button may be swallowed, and only in pen-only mode, which is reserved
///     for applications that read the pen stream themselves;
///   * moves at the pen's own position are always passed, otherwise the cursor would freeze.
/// </summary>
public static class MouseGatePolicy
{
    /// <summary>
    /// Windows stamps mouse messages it synthesizes from touch/pen input with this signature in
    /// the message's extra info (the low byte carries flags). Neutral mouse messages report 0.
    /// </summary>
    public const long PointerPromotionSignature = 0xFF515700;

    public static bool IsPromotedPointer(long extraInfo) =>
        (extraInfo & 0xFFFFFF00L) == PointerPromotionSignature;

    public static bool ShouldSuppress(in MouseGateInput input)
    {
        if (input.Injected || !input.PenInContact || input.Message == MouseGateMessage.Other)
            return false;

        var atPen = Math.Abs(input.X - input.PenX) <= input.PositionTolerance
            && Math.Abs(input.Y - input.PenY) <= input.PositionTolerance;

        return input.Message switch
        {
            // The pen's own promoted movement lands exactly on the pen position: always pass it.
            MouseGateMessage.Move => !atPen,

            // A promoted button is what a legacy application (osu!stable) uses as its click, so it
            // is only filtered for applications that already consume the pen stream. Real mouse
            // buttons never carry the promotion signature and therefore never reach this branch.
            MouseGateMessage.LeftButtonDown or MouseGateMessage.LeftButtonUp =>
                input.PenOnlyMode && atPen && IsPromotedPointer(input.ExtraInfo),

            _ => false
        };
    }
}
