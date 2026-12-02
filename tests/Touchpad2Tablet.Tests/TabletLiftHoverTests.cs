using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The pen must not jump when the finger is lifted. Sending an out-of-range report at (0,0) made games
/// that hand the cursor back to their mouse handler the instant the pen leaves range snap the crosshair to
/// wherever the physical mouse was, so "lift" is encoded as a hover at the last position instead. These
/// tests pin that shape so a future refactor cannot quietly reintroduce the jump.
/// </summary>
public class TabletLiftHoverTests
{
    private const ushort LastX = 7_321;
    private const ushort LastY = 4_197;

    [Fact]
    public void LiftingKeepsThePositionAndStaysInRange()
    {
        var report = TabletPenReport.Build(LastX, LastY, tipDown: false, pressure: 0, inRange: true);

        Assert.Equal(LastX, (ushort)(report[1] | (report[2] << 8)));
        Assert.Equal(LastY, (ushort)(report[3] | (report[4] << 8)));
        Assert.Equal(0, (ushort)(report[6] | (report[7] << 8)));

        // bit 0 = in range, bit 2 = tip switch: a lift must clear only the tip.
        Assert.True((report[5] & TabletPenReport.FlagInRange) != 0, "lift must stay in range");
        Assert.True((report[5] & 0x04) == 0, "lift must not report a pressed tip");
    }

    [Fact]
    public void TheOldOutOfRangeHeartbeatWouldHaveMovedThePen()
    {
        // What the app used to send on every lift: position zeroed and the pen taken out of range.
        var oldShape = TabletPenReport.Build(0, 0, tipDown: false, pressure: 0, inRange: false);

        Assert.Equal(0, (ushort)(oldShape[1] | (oldShape[2] << 8)));
        Assert.Equal(0, (ushort)(oldShape[3] | (oldShape[4] << 8)));
        Assert.True((oldShape[5] & TabletPenReport.FlagInRange) == 0);

        // The hover shape differs precisely in the two fields that made games move the cursor.
        var hover = TabletPenReport.Build(LastX, LastY, tipDown: false, pressure: 0, inRange: true);
        Assert.NotEqual(oldShape[1], hover[1]);
        Assert.NotEqual(oldShape[5], hover[5]);
    }

    [Fact]
    public void APressAfterAHoverStillCarriesThePressure()
    {
        var hover = TabletPenReport.Build(LastX, LastY, tipDown: false, pressure: 0, inRange: true);
        var press = TabletPenReport.Build(LastX, LastY, tipDown: true, pressure: 512, inRange: true);

        // same place, only the tip and pressure change - that is what makes a click land where the user aims
        Assert.Equal(hover[1], press[1]);
        Assert.Equal(hover[3], press[3]);
        Assert.True((press[5] & 0x04) != 0);
        Assert.Equal(512, (ushort)(press[6] | (press[7] << 8)));
    }
}
