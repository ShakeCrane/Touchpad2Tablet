using System;

namespace Touchpad2Tablet.Core.Mapping;

/// <summary>
/// The four area numbers plus the three transforms, captured together.
///
/// They used to be read one field at a time on the raw-input thread while the UI thread was writing them one at a
/// time. Choosing "16:9" or "fill" writes all four in a row, so one frame could be mapped with the new left edge
/// and the old width - a jump of up to the whole screen for a single frame.
///
/// Putting them in a struct was not enough on its own: a seven-field struct is 48 bytes and an assignment to it is
/// not atomic, so the frame thread could still see half of the old value and half of the new one. Publish it through
/// <see cref="AreaSnapshotHolder"/> - a reference swap, which is atomic - and read the reference instead.
/// </summary>
public sealed record AreaSnapshot(
    double Left,
    double Top,
    double Width,
    double Height,
    bool InvertX,
    bool InvertY,
    double RotationDegrees)
    : AreaMapping(Left, Top, Width, Height, InvertX, InvertY, RotationDegrees)
{
    public AreaMapping ToMapping() => this;
}

/// <summary>
/// Holds the current snapshot behind a reference. Writing a reference is atomic, so the frame thread reads either the
/// whole old snapshot or the whole new one - never a mix of the two.
/// </summary>
public sealed class AreaSnapshotHolder
{
    private AreaSnapshot _value;

    public AreaSnapshotHolder(AreaSnapshot initial) => _value = initial;

    /// <summary>Replaces the snapshot in one step. Called from the UI thread while a frame may be in flight.</summary>
    public void Publish(AreaSnapshot snapshot) => System.Threading.Volatile.Write(ref _value, snapshot);

    /// <summary>Reads the current snapshot, for the frame thread.</summary>
    public AreaSnapshot Read() => System.Threading.Volatile.Read(ref _value);
}
