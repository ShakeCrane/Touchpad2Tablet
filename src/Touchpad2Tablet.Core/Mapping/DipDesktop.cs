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
    public static (double X, double Y) ToPhysicalNormalized(
        (double X, double Y) normalized, IReadOnlyList<MonitorSpan> monitors,
        double virtualWidth, double virtualHeight) =>
        new Plan(monitors, virtualWidth, virtualHeight).Map(normalized);

    /// <summary>Build once when Windows changes the display layout. Immutable on the input thread.</summary>
    public sealed class Plan
    {
        private readonly record struct Band(double Start, double End, double Offset, double Length);
        private readonly Band[] _x, _y;
        private readonly bool _valid;

        public Plan(IReadOnlyList<MonitorSpan> monitors, double width, double height)
        {
            _valid = monitors.Count != 0 && width > 0 && height > 0;
            _x = _valid ? Prepare(monitors, width, true) : [];
            _y = _valid ? Prepare(monitors, height, false) : [];
        }

        private static Band[] Prepare(IReadOnlyList<MonitorSpan> monitors, double extent, bool horizontal)
        {
            if (monitors.Count < 2) return [];
            double Origin(MonitorSpan m) => horizontal ? m.PhysicalX : m.PhysicalY;
            double Length(MonitorSpan m) => horizontal ? m.PhysicalWidth : m.PhysicalHeight;
            // Split at each edge. Shared pixels count once, at the finest logical
            // resolution covering them. This preserves other columns in stacked layouts.
            var edges = monitors.SelectMany(m => new[] { Origin(m), Origin(m) + Length(m) })
                .Distinct().Order().ToArray();
            var parts = new List<(double Start, double Length, double Weight)>();
            double total = 0;
            for (int i = 1; i < edges.Length; i++)
            {
                var start = edges[i - 1];
                var length = edges[i] - start;
                var scale = double.PositiveInfinity;
                foreach (var monitor in monitors)
                    if (Origin(monitor) <= start && Origin(monitor) + Length(monitor) >= edges[i])
                        scale = Math.Min(scale, monitor.Scale > 0 ? monitor.Scale : 1);
                if (!double.IsFinite(scale)) continue;
                parts.Add((start, length, length / scale));
                total += length / scale;
            }
            if (!(total > 0)) return [];
            var bands = new Band[parts.Count];
            double position = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];
                var next = i == parts.Count - 1 ? 1 : position + part.Weight / total;
                bands[i] = new(position, next, (part.Start - edges[0]) / extent, part.Length / extent);
                position = next;
            }
            return bands;
        }

        public (double X, double Y) Map((double X, double Y) point) =>
            _valid ? (Project(point.X, _x), Project(point.Y, _y)) : point;

        private static double Project(double value, Band[] bands)
        {
            value = Math.Clamp(value, 0, 1);
            foreach (var band in bands)
                if (value <= band.End)
                    return Math.Clamp(band.Offset + (value - band.Start) / (band.End - band.Start) * band.Length, 0, 1);
            return value;
        }
    }
}
