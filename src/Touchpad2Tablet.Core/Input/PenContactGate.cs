using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Input;

/// <summary>What the pen should do with the contacts of one frame.</summary>
public enum PenContactAction
{
    /// <summary>No contact: lift the pen.</summary>
    Lift,

    /// <summary>One contact and it is the one the pen is already on (or the pen has no contact yet).</summary>
    Press,

    /// <summary>One contact, but it is not the one the pen was on: move without pressing.</summary>
    Hover
}

/// <summary>
/// Which finger the pen is allowed to press on.
///
/// Without this, brushing the pad with a second finger lifts the pen (multi-touch releases it, by design) and then,
/// as soon as one finger remains, the pen presses down again - on whichever finger survived. In "touch clicks"
/// mode that is an extra click somewhere the player never meant to click.
///
/// The rule: after a multi-touch frame the pen forgets which finger it was on and waits for a frame that starts
/// from no contact at all before pressing again. A single finger that stays put keeps the pen.
/// </summary>
public static class PenContactGate
{
    public static PenContactAction Decide(uint? boundContactId, IReadOnlyList<uint> contactIds, bool afterMultiTouch)
        => Decide(boundContactId, contactIds.Count, contactIds.Count == 1 ? contactIds[0] : 0, afterMultiTouch);

    public static PenContactAction Decide(uint? boundContactId, int count, uint singleId, bool afterMultiTouch)
    {
        if (count == 0)
            return PenContactAction.Lift;

        // More than one contact: the pen is not allowed to stay pressed, and the binding is forgotten - the next
        // press must come from a clean single finger rather than from whichever finger happens to remain.
        if (count > 1)
            return PenContactAction.Lift;

        if (afterMultiTouch)
            return PenContactAction.Hover;

        if (boundContactId is null)
            return PenContactAction.Press;

        return boundContactId.Value == singleId ? PenContactAction.Press : PenContactAction.Hover;
    }
}
