using AsusTouchpad;
using Touchpad2Tablet.Core.Mapping;

namespace Touchpad2Tablet.App;

// Turns a touchpad point into a desktop point: the piece of the window that has nothing to do with the window.
internal static class CoordinateMapper
{
    /// <summary>Maps with an area captured on the UI thread, so one frame cannot see half of an update.</summary>
    public static (double X, double Y) Map(TouchPoint point, AreaSnapshot area) =>
        AreaMapper.Map(point.X / 65535d, point.Y / 65535d, area.ToMapping());

    /// <summary>Captures everything the frame path needs, in one immutable value.</summary>
    public static AreaSnapshot Snapshot(AppSettings settings) => new(
        settings.AreaLeft / 100d,
        settings.AreaTop / 100d,
        settings.AreaWidth / 100d,
        settings.AreaHeight / 100d,
        settings.InvertX,
        settings.InvertY,
        settings.RotationDegrees);

    public static (double X, double Y) Map(TouchPoint point, AppSettings settings) =>
        AreaMapper.Map(point.X / 65535d, point.Y / 65535d, new AreaMapping(
            settings.AreaLeft / 100d,
            settings.AreaTop / 100d,
            settings.AreaWidth / 100d,
            settings.AreaHeight / 100d,
            settings.InvertX,
            settings.InvertY,
            settings.RotationDegrees));
}

/// <summary>
/// The last point the backend actually received, next to what produced it. A "the cursor is in the wrong
/// place" report is only actionable when raw, normalised, area-mapped and published values are all visible.
/// </summary>
