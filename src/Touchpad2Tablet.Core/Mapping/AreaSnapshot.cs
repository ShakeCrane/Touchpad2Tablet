using System;

namespace Touchpad2Tablet.Core.Mapping;

/// <summary>
/// The four area numbers plus the three transforms, captured together.
///
/// They used to be read one field at a time on the raw-input thread while the UI thread was writing them one at a
/// time. Choosing "16:9" or "fill" writes all four in a row, so one frame could be mapped with the new left edge
/// and the old width - a jump of up to the whole screen for a single frame.
/// </summary>
public readonly record struct AreaSnapshot(
    double Left,
    double Top,
    double Width,
    double Height,
    bool InvertX,
    bool InvertY,
    double RotationDegrees)
{
    public AreaMapping ToMapping() => new(Left, Top, Width, Height, InvertX, InvertY, RotationDegrees);
}
