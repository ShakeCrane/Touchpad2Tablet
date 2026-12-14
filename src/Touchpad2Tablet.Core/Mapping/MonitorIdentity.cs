using System;
using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Mapping;

/// <summary>
/// Remembers which display the player picked, not just its position in a list.
///
/// The index is "primary first, then left to right", so unplugging a monitor or changing which one is primary
/// renumbers everything: a profile that said "only display 2" silently started aiming at a different screen, with no
/// hint anywhere. The identity of the display is its physical rectangle, which survives renumbering (and survives a
/// scale change, which does not move the pixels).
/// </summary>
public static class MonitorIdentity
{
    /// <summary>A stable, human-readable identity for one display, e.g. <c>1920,0,2560x1440</c>.</summary>
    public static string For(int x, int y, int width, int height) => $"{x},{y},{width}x{height}";

    /// <summary>A size-only match is provisional until the selected display returns.</summary>
    public static (int Index, bool Temporary) Resolve(string? identity, string? deviceKey,
        int savedIndex, IReadOnlyList<MonitorSpan> monitors, IReadOnlyList<string> keys)
    {
        if (!string.IsNullOrEmpty(deviceKey))
            for (int i = 0; i < Math.Min(keys.Count, monitors.Count); i++)
                if (keys[i] == deviceKey) return (i, false);

        var match = Match(identity, monitors);
        var index = match >= 0 ? match : Math.Clamp(savedIndex, 0, Math.Max(0, monitors.Count - 1));
        if (!string.IsNullOrEmpty(deviceKey)) return (index, true);
        if (string.IsNullOrWhiteSpace(identity)) return (index, false);
        if (match < 0) return (index, true);
        var m = monitors[match];
        return (index, identity != For((int)m.PhysicalX, (int)m.PhysicalY, (int)m.PhysicalWidth, (int)m.PhysicalHeight));
    }

    /// <summary>
    /// Index of the display that matches the stored identity, or -1 when it is gone. A display moved sideways keeps
    /// its size; if no rectangle matches exactly, the first display with the same size wins.
    /// </summary>
    public static int Match(string? identity, IReadOnlyList<MonitorSpan> monitors)
    {
        if (string.IsNullOrWhiteSpace(identity) || monitors.Count == 0)
            return -1;

        var parts = identity.Trim().Split(',', 'x');
        if (parts.Length != 4
            || !int.TryParse(parts[0], out var x)
            || !int.TryParse(parts[1], out var y)
            || !int.TryParse(parts[2], out var width)
            || !int.TryParse(parts[3], out var height))
            return -1;

        for (var index = 0; index < monitors.Count; index++)
        {
            var monitor = monitors[index];
            if ((int)monitor.PhysicalX == x && (int)monitor.PhysicalY == y
                && (int)monitor.PhysicalWidth == width && (int)monitor.PhysicalHeight == height)
                return index;
        }

        // It moved: same size, different corner. Better than aiming at whatever now sits at that number.
        for (var index = 0; index < monitors.Count; index++)
        {
            var monitor = monitors[index];
            if ((int)monitor.PhysicalWidth == width && (int)monitor.PhysicalHeight == height)
                return index;
        }

        return -1;
    }
}
