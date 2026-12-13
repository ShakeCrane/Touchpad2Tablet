using System;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The last observation-window conclusion, kept only while it still describes the recent past.
///
/// "Only while recent" is a rule, not a detail: a conclusion from twenty minutes ago must not keep a fresh report
/// marked as a problem. It used to be one inline condition inside the window, so the expiry could only be checked by
/// waiting twenty minutes.
/// </summary>
public static class DiagnoseFindingCache
{
    /// <summary>How long a window conclusion stays relevant.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public static bool IsRecent(DateTimeOffset nowUtc, DateTimeOffset? observedAtUtc) =>
        observedAtUtc is { } at && nowUtc - at < Lifetime;

    /// <summary>
    /// The same rule measured with a clock that only moves forward. A wall clock set back an hour made an old
    /// conclusion look newer than it is, which is the one direction that matters: a stale finding kept a fresh report
    /// marked as a problem.
    /// </summary>
    public static bool IsRecentMonotonic(long nowMs, long observedAtMs) =>
        observedAtMs != 0 && nowMs >= observedAtMs && nowMs - observedAtMs < Lifetime.TotalMilliseconds;

    /// <summary>The conclusion to keep when the age is measured monotonically, or null once it has expired.</summary>
    public static DiagnosticFinding? RecentMonotonic(long nowMs, long observedAtMs, DiagnosticFinding? finding) =>
        finding is not null && IsRecentMonotonic(nowMs, observedAtMs) ? finding : null;

    /// <summary>The conclusion to keep, or null once it has expired.</summary>
    public static DiagnosticFinding? Recent(DateTimeOffset nowUtc, DateTimeOffset? observedAtUtc,
        DiagnosticFinding? finding) =>
        finding is not null && IsRecent(nowUtc, observedAtUtc) ? finding : null;
}
