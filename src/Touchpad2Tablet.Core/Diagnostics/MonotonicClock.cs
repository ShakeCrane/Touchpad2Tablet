using System;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// A clock that only moves forward, for "do this again in five seconds" decisions.
///
/// Every retry and grace period used to be a <see cref="DateTime"/> taken from the wall clock. That clock can be set
/// back - manually, by a flat CMOS battery, or by a large NTP correction - and every deadline then sits a full hour in
/// the future: the tablet is not retried, the pen stays attached after the window lost focus, and the log says nothing
/// about waiting for a time that already passed. <see cref="Environment.TickCount64"/> is monotonic, 64-bit (it does
/// not wrap for about 292 million years) and needs no extra dependency.
///
/// The wall clock stays where it belongs: in log lines and in the report.
/// </summary>
public static class MonotonicClock
{
    /// <summary>Milliseconds since the machine started. Only differences between two readings are meaningful.</summary>
    public static long NowMs => Environment.TickCount64;

    /// <summary>A deadline this many milliseconds from now.</summary>
    public static long Deadline(double milliseconds) => NowMs + (long)Math.Max(0, milliseconds);

    /// <summary>True when the deadline has passed. A deadline of 0 means "nothing scheduled".</summary>
    public static bool IsDue(long deadline) => deadline != 0 && NowMs >= deadline;
}
