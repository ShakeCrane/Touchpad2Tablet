using System;

namespace Touchpad2Tablet.Core.Input;

/// <summary>Immutable virtual desktop fractions, computed outside the input thread.</summary>
public sealed record GameDisplay(double Left, double Top, double Width, double Height)
{
    public static GameDisplay? Create(int left, int top, int right, int bottom,
        int x, int y, int width, int height)
    {
        if (width <= 0 || height <= 0 || right <= left || bottom <= top ||
            left < x || top < y || right > (long)x + width || bottom > (long)y + height)
            return null;
        return new GameDisplay(((double)left - x) / width, ((double)top - y) / height,
            ((double)right - left) / width, ((double)bottom - top) / height);
    }

    public (double X, double Y) Map((double X, double Y) point) =>
        (Left + Math.Clamp(point.X, 0, 1) * Width, Top + Math.Clamp(point.Y, 0, 1) * Height);
}
