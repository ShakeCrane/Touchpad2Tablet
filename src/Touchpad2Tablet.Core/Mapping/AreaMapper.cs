namespace Touchpad2Tablet.Core.Mapping;

/// <summary>
/// Maps a normalised touchpad position (0..1 inside the device's logical range) onto the
/// configured active area. The area is expressed as fractions of the physical device, so the
/// same settings work on any Precision Touchpad regardless of its logical resolution.
/// </summary>
public sealed record AreaMapping(
    double Left = 0,
    double Top = 0,
    double Width = 1,
    double Height = 1,
    bool InvertX = false,
    bool InvertY = false,
    double RotationDegrees = 0);

public static class AreaMapper
{
    /// <summary>
    /// Returns the mapped position in 0..1, clamped, with rotation applied about the area centre.
    /// Left/Top/Width/Height are clamped so a corrupt settings file can never produce a division
    /// by zero or an inverted area.
    /// </summary>
    public static (double X, double Y) Map(double normalizedX, double normalizedY, AreaMapping mapping)
    {
        var left = Math.Clamp(mapping.Left, 0, 0.95);
        var top = Math.Clamp(mapping.Top, 0, 0.95);
        var width = Math.Clamp(mapping.Width, 0.05, 1 - left);
        var height = Math.Clamp(mapping.Height, 0.05, 1 - top);

        var x = Math.Clamp((normalizedX - left) / width, 0, 1);
        var y = Math.Clamp((normalizedY - top) / height, 0, 1);

        if (mapping.InvertX)
            x = 1 - x;
        if (mapping.InvertY)
            y = 1 - y;

        var rotation = mapping.RotationDegrees % 360;
        if (Math.Abs(rotation) > 0.001)
        {
            var radians = rotation * Math.PI / 180d;
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);
            var dx = x - 0.5;
            var dy = y - 0.5;
            x = 0.5 + dx * cos - dy * sin;
            y = 0.5 + dx * sin + dy * cos;
            x = Math.Clamp(x, 0, 1);
            y = Math.Clamp(y, 0, 1);
        }

        return (x, y);
    }
}
