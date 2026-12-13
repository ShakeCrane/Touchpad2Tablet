using System;
using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Mapping;

/// <summary>One display, in both physical pixels and in its own scale factor.</summary>
public readonly record struct MonitorSpan(
    double PhysicalX,
    double PhysicalY,
    double PhysicalWidth,
    double PhysicalHeight,
    double Scale)
{
    public double DipWidth => Scale <= 0 ? PhysicalWidth : PhysicalWidth / Scale;
    public double DipHeight => Scale <= 0 ? PhysicalHeight : PhysicalHeight / Scale;
}

/// <summary>
/// Spreads the touchpad evenly over a desktop whose displays do not all use the same scale factor.
///
/// The old code mapped 0..1 linearly onto the virtual screen's <em>physical</em> pixels. On a 200% monitor beside a
/// 100% one that is not even: the same millimetre of finger travel moved the cursor twice as far, in screen terms, on
/// one display as on the other, so "one patch of touchpad is one patch of screen" stopped being true.
///
/// Displays are laid out as consecutive bands whose sizes are their DIP sizes, in the same order as their physical
/// positions. A band is exactly what a viewer perceives: equally big monitors get equally big bands regardless of the
/// scale Windows applies to them, and inside a band the mapping stays linear in physical pixels.
/// </summary>
public static class DipDesktop
{
    /// <summary>
    /// Maps a position in the touchpad's 0..1 space to the desktop's 0..1 physical space.
    /// </summary>
    public static (double X, double Y) ToPhysicalNormalized(
        (double X, double Y) normalized,
        IReadOnlyList<MonitorSpan> monitors,
        double virtualWidth,
        double virtualHeight)
    {
        if (monitors.Count == 0 || virtualWidth <= 0 || virtualHeight <= 0)
            return normalized;

        var x = Math.Clamp(normalized.X, 0d, 1d);
        var y = Math.Clamp(normalized.Y, 0d, 1d);

        var byX = Sorted(monitors, horizontal: true);
        var byY = Sorted(monitors, horizontal: false);

        var (physicalX, _) = AlongAxis(x, byX, horizontal: true);
        var (physicalY, _) = AlongAxis(y, byY, horizontal: false);

        return (Math.Clamp(physicalX / virtualWidth, 0d, 1d), Math.Clamp(physicalY / virtualHeight, 0d, 1d));
    }

    private static List<MonitorSpan> Sorted(IReadOnlyList<MonitorSpan> monitors, bool horizontal)
    {
        var copy = new List<MonitorSpan>(monitors);
        copy.Sort((a, b) => horizontal
            ? a.PhysicalX.CompareTo(b.PhysicalX)
            : a.PhysicalY.CompareTo(b.PhysicalY));
        return copy;
    }

    /// <summary>Walks the bands along one axis; <paramref name="position"/> is 0..1 over the whole run.</summary>
    private static (double Physical, double BandFraction) AlongAxis(double position, List<MonitorSpan> ordered,
        bool horizontal)
    {
        var total = 0d;
        foreach (var monitor in ordered)
            total += horizontal ? monitor.DipWidth : monitor.DipHeight;

        if (total <= 0)
            return (position, position);

        var target = position * total;
        var consumed = 0d;

        foreach (var monitor in ordered)
        {
            var span = horizontal ? monitor.DipWidth : monitor.DipHeight;
            if (span <= 0)
                continue;

            if (target <= consumed + span || ReferenceEquals(monitor, ordered[^1]))
            {
                var fraction = Math.Clamp((target - consumed) / span, 0d, 1d);
                var origin = horizontal ? monitor.PhysicalX : monitor.PhysicalY;
                var length = horizontal ? monitor.PhysicalWidth : monitor.PhysicalHeight;
                return (origin + (fraction * length), fraction);
            }

            consumed += span;
        }

        return (position, position);
    }
}
