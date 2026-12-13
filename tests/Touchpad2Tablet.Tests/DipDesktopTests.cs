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
}
