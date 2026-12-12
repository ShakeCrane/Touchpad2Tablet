using System;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// The two bits of arithmetic in the report's runtime block. Both have a "not started" answer that used to be easy
/// to get wrong in the other direction (a negative number where the report claims a measurement).
/// </summary>
public static class SessionTiming
{
    /// <summary>Seconds since the session started; zero when there is no session.</summary>
    public static double CaptureSeconds(DateTimeOffset nowUtc, DateTimeOffset? captureStartedUtc)
    {
        if (captureStartedUtc is not { } started)
            return 0;

        var seconds = (nowUtc - started).TotalSeconds;
        return seconds > 0 ? seconds : 0;
    }

    /// <summary>CPU used by the session, or -1 when there is no session to attribute it to.</summary>
    public static double SessionCpuMs(double processCpuMs, double? sessionStartCpuMs)
    {
        if (sessionStartCpuMs is not { } started)
            return -1;

        var used = processCpuMs - started;
        // a clock that went backwards, or a restart, must not report negative work
        return used > 0 ? used : 0;
    }
}
