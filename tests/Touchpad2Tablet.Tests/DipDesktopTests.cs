using Touchpad2Tablet.Core.Mapping;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A 200% display beside a 100% one used to make the same finger travel move the cursor twice as far, in screen terms,
/// on one display as on the other: the mapping was linear in physical pixels, and those are not the same physical size.
/// </summary>
public class DipDesktopTests
{
    // 1920x1080 at 100% next to 1920x1080 at 200%; together they are 3840 physical pixels wide
    private static readonly MonitorSpan[] Mixed =
    {
        new(PhysicalX: 0, PhysicalY: 0, PhysicalWidth: 1920, PhysicalHeight: 1080, Scale: 1.0),
        new(PhysicalX: 1920, PhysicalY: 0, PhysicalWidth: 1920, PhysicalHeight: 1080, Scale: 2.0)
    };

    [Fact]
    public void ASingleDisplayIsUnchangedAtAnyScale()
    {
        var only = new[] { new MonitorSpan(0, 0, 3840, 2160, 2.0) };

        var (x, y) = DipDesktop.ToPhysicalNormalized((0.25, 0.75), only, 3840, 2160);

        Assert.Equal(0.25, x, 6);
        Assert.Equal(0.75, y, 6);
    }

    [Fact]
    public void TheBandsFollowDipSize()
    {
        Assert.Equal(1920, Mixed[0].DipWidth);
        Assert.Equal(960, Mixed[1].DipWidth);
    }

    [Fact]
    public void TheFractionIsPreservedInsideEachDisplay()
    {
        // the first display owns the first 2/3 of the range; a quarter of the way into it is 480 of 1920 pixels
        var first = DipDesktop.ToPhysicalNormalized((0.5 / 3.0, 0.5), Mixed, 3840, 1080);
        Assert.Equal(480d / 3840d, first.X, 6);

        // the second owns the last 1/3, and 0.95 lands three quarters of the way into it
        var second = DipDesktop.ToPhysicalNormalized((2.0 / 3.0 + (0.25 / 3.0), 0.5), Mixed, 3840, 1080);
        Assert.Equal((1920 + (0.25 * 1920)) / 3840d, second.X, 6);
    }

    [Fact]
    public void TheSameShareOfTheRangeTravelsTheSamePhysicalDistance()
    {
        // 10% of the whole range inside each display, measured in that display's own DIPs
        var insideFirst = DipDesktop.ToPhysicalNormalized((0.10, 0.5), Mixed, 3840, 1080);
        var insideSecond = DipDesktop.ToPhysicalNormalized((2.0 / 3.0 + 0.10, 0.5), Mixed, 3840, 1080);

        var firstDip = insideFirst.X * 3840;                       // 100% display: physical == DIP
        var secondDip = ((insideSecond.X * 3840) - 1920) / 2.0;    // 200% display: physical / 2

        // the same share of the whole range travels a DIP distance proportional to that display's share of it
        // the invariant is DIP equality: 10% of the range is the same physical distance on both displays
        Assert.Equal(288d, firstDip, 3);
        Assert.Equal(288d, secondDip, 3);

        // and it is what the old code got wrong - the same travel is a different number of physical pixels per display
        var firstPhysical = insideFirst.X * 3840;
        var secondPhysical = (insideSecond.X * 3840) - 1920;
        Assert.Equal(firstPhysical * 2, secondPhysical, 3);
    }

    [Fact]
    public void ClampingKeepsThePointerOnTheDesktop()
    {
        var (x, y) = DipDesktop.ToPhysicalNormalized((5, -5), Mixed, 3840, 1080);

        Assert.InRange(x, 0d, 1d);
        Assert.InRange(y, 0d, 1d);
    }

    [Fact]
    public void NoDisplaysMeansNoChange()
    {
        var (x, y) = DipDesktop.ToPhysicalNormalized((0.3, 0.4), System.Array.Empty<MonitorSpan>(), 3840, 1080);

        Assert.Equal(0.3, x, 6);
        Assert.Equal(0.4, y, 6);
    }

    [Fact]
    public void StackedDisplaysAreHandledVerticallyToo()
    {
        var stacked = new[]
        {
            new MonitorSpan(0, 0, 1920, 1080, 1.0),
            new MonitorSpan(0, 1080, 1280, 720, 1.5)   // 853 DIP tall
        };

        var lower = DipDesktop.ToPhysicalNormalized((0.5, 0.95), stacked, 1920, 1800);

        Assert.True(lower.Y > 1080d / 1800d, $"lower display was at {lower.Y}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NegativeOriginAndSharedAxisAreContinuous(bool vertical)
    {
        var before = new MonitorSpan(vertical ? 0 : -1000, vertical ? -1000 : 0, 1000, 1000, 1);
        var primary = new MonitorSpan(0, 0, 1000, 1000, 2);
        var plan = new DipDesktop.Plan([primary, before], vertical ? 1000 : 2000, vertical ? 2000 : 1000);
        for (var i = 0; i <= 1000; i++)
        {
            var t = i / 1000d;
            var (x, y) = plan.Map((t, t));
            Assert.Equal(t, vertical ? x : y, 9);
            Assert.Equal(t <= 2d / 3 ? t * .75 : 1.5 * t - .5, vertical ? y : x, 9);
        }
    }

    [Fact]
    public void OverlappingProjectionsAndChangedTopologyKeepOldSnapshotsIntact()
    {
        MonitorSpan[] spans = [new(-800, -400, 800, 800, 1), new(0, 0, 1200, 800, 1)];
        var plan = new DipDesktop.Plan(spans, 2000, 1200);
        spans[0] = default;
        Assert.Equal((0.2, 0.7), plan.Map((0.2, 0.7)));
    }

    [Fact]
    public async Task PreparedLayoutDoesNotAllocateOnTheInputThread()
    {
        var plan = new DipDesktop.Plan(Mixed, 3840, 1080);
        double sum = 0;
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (int i = 0; i < 10_000; i++) sum += plan.Map((i / 10000d, 0.5)).X;
        });
        Assert.True(sum > 0);
    }

    [Fact]
    public void StackedColumnOnlyCountsOnceBesideHighDpiScreen()
    {
        var plan = new DipDesktop.Plan([
            new(0, 0, 3840, 2160, 2),
            new(-1920, 0, 1920, 1080, 1),
            new(-1920, 1080, 1920, 1080, 1)], 5760, 2160);
        var center = plan.Map((0.5, 0.5));
        Assert.Equal(1920, center.X * 5760, 8);
        Assert.Equal(1080, center.Y * 2160, 8);
        Assert.Equal(3840, plan.Map((0.75, 0.8)).X * 5760, 8);
    }
}
