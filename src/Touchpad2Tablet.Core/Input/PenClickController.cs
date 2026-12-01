namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// What a touchpad contact means for the pen tip. A precision touchpad has no hover state, so the
/// finger is always "down" while it moves; turning every contact into a click therefore turns every
/// cursor movement into a button-held drag. That is fine for osu! gameplay and inconvenient in
/// menus, so the product ships both behaviours and lets the user pick.
/// </summary>
public enum PenClickMode
{
    /// <summary>Never press the tip; the cursor follows the finger and clicks come from the keyboard.</summary>
    MoveOnly = 0,

    /// <summary>Press the tip for as long as a finger is in contact (tablet-like tap on contact).</summary>
    ContactClicks = 1
}

/// <summary>
/// Turns a stream of single-finger frames into per-frame tip state. Kept free of Windows calls so
/// the mapping from contact to button state can be unit tested.
/// </summary>
public sealed class PenClickController
{
    private bool _inContact;
    private double _lastX;
    private double _lastY;

    public PenClickMode Mode { get; set; } = PenClickMode.MoveOnly;

    public bool InContact => _inContact;

    /// <summary>
    /// Records one single-finger frame (normalised 0..1 coordinates) and returns whether the pen
    /// tip must be pressed for that frame.
    /// </summary>
    public bool OnFrame(double x, double y, long timestampMs)
    {
        _inContact = true;
        _lastX = x;
        _lastY = y;

        return Mode == PenClickMode.ContactClicks;
    }

    /// <summary>
    /// Ends the current contact. Returns the last position so callers can finish the stroke exactly
    /// where the finger lifted.
    /// </summary>
    public bool TryEndContact(out double x, out double y)
    {
        x = _lastX;
        y = _lastY;
        var was = _inContact;
        _inContact = false;
        return was;
    }
}
