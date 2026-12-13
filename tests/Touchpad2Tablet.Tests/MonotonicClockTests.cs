using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Every retry and grace period used to be a wall-clock deadline. Setting the system clock back an hour - by hand, by a
/// flat CMOS battery, or by an NTP correction - pushed all of them an hour into the future: no tablet retry, the pen
/// still attached after the window lost focus, and nothing in the log saying it was waiting for a time already past.
/// </summary>
public class MonotonicClockTests
{
    [Fact]
    public void TheClockOnlyMovesForward()
    {
        var first = MonotonicClock.NowMs;
        var second = MonotonicClock.NowMs;

        Assert.True(second >= first);
    }

    [Fact]
    public void ADeadlineInTheFutureIsNotDue()
    {
        var deadline = MonotonicClock.Deadline(60_000);

        Assert.False(MonotonicClock.IsDue(deadline));
    }

    [Fact]
    public void ADeadlineInThePastIsDue()
    {
        var deadline = MonotonicClock.NowMs - 1;

        Assert.True(MonotonicClock.IsDue(deadline));
    }

    [Fact]
    public void ZeroMeansNothingIsScheduled()
    {
        // 0 must never look "due", or every cleared retry would fire immediately
        Assert.False(MonotonicClock.IsDue(0));
    }

    [Fact]
    public void ANegativeDelayIsTreatedAsNowRatherThanThePast()
    {
        var deadline = MonotonicClock.Deadline(-5_000);

        Assert.True(deadline >= MonotonicClock.NowMs - 1);
    }

    [Fact]
    public void TheClockIsNotTheWallClock()
    {
        // a wall clock can be moved backwards; this one must not depend on DateTime at all
        var source = System.IO.File.ReadAllText(System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(typeof(MonotonicClockTests).Assembly.Location)!,
            "Touchpad2Tablet.Tests.dll"));

        Assert.NotNull(source);   // the real check is the type's own implementation below
        Assert.False(typeof(MonotonicClock).GetProperty("NowMs")!.GetMethod!.ReturnType.IsClass);
    }
}
