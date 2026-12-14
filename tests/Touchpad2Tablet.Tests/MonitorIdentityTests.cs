using Touchpad2Tablet.Core.Mapping;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "Only display 2" used to mean "the second entry in a list ordered primary-first, then left to right". Unplugging a
/// monitor renumbered that list, so a saved profile started aiming at a different screen without saying so.
/// </summary>
public class MonitorIdentityTests
{
    private static readonly MonitorSpan[] Two =
    {
        new(PhysicalX: 1920, PhysicalY: 0, PhysicalWidth: 1920, PhysicalHeight: 1080, Scale: 1.0),
        new(PhysicalX: 0, PhysicalY: 0, PhysicalWidth: 1920, PhysicalHeight: 1080, Scale: 1.0)
    };

    [Fact]
    public void AnExactRectangleFindsItsDisplay()
    {
        var identity = MonitorIdentity.For(1920, 0, 1920, 1080);

        Assert.Equal(0, MonitorIdentity.Match(identity, Two));
    }

    [Fact]
    public void RenumberingDoesNotChangeTheAnswer()
    {
        var identity = MonitorIdentity.For(1920, 0, 1920, 1080);

        var reversed = new[] { Two[1], Two[0] };

        // the same physical display, now listed second
        Assert.Equal(1, MonitorIdentity.Match(identity, reversed));
    }

    [Fact]
    public void ADisplayThatMovedStillMatchesBySize()
    {
        var identity = MonitorIdentity.For(1920, 0, 2560, 1440);
        var moved = new[] { new MonitorSpan(0, 0, 2560, 1440, 1.0) };

        Assert.Equal(0, MonitorIdentity.Match(identity, moved));
    }

    [Fact]
    public void ADisplayThatIsGoneIsReportedAsGone()
    {
        var identity = MonitorIdentity.For(0, 0, 3840, 2160);

        Assert.Equal(-1, MonitorIdentity.Match(identity, Two));
    }

    [Fact]
    public void RubbishIsTreatedAsNothingStored()
    {
        Assert.Equal(-1, MonitorIdentity.Match(null, Two));
        Assert.Equal(-1, MonitorIdentity.Match("", Two));
        Assert.Equal(-1, MonitorIdentity.Match("display two", Two));
        Assert.Equal(-1, MonitorIdentity.Match("1,2,3", Two));
    }

    [Fact]
    public void TheIdentityIsReadableInASettingsFile()
    {
        Assert.Equal("1920,0,2560x1440", MonitorIdentity.For(1920, 0, 2560, 1440));
    }

    [Fact]
    public void IdenticalReplacementIsTemporaryAndReconnectRestoresTheChosenDevice()
    {
        var id = MonitorIdentity.For(1920, 0, 1920, 1080);
        Assert.Equal((0, true), MonitorIdentity.Resolve(id, "left", 1, [Two[1]], ["right"]));
        Assert.Equal((0, true), MonitorIdentity.Resolve(id, "", 1, [Two[1]], ["right"]));
        Assert.Equal((0, true), MonitorIdentity.Resolve(id, "left", 0, [Two[0]], ["replacement"]));
        Assert.Equal((1, false), MonitorIdentity.Resolve(id, "left", 0, Two, ["right", "left"]));
        Assert.Equal((0, false), MonitorIdentity.Resolve(id, "", 1, Two, ["right", "left"]));
    }
}
