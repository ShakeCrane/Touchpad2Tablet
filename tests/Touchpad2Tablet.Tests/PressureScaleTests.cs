using Touchpad2Tablet.Core.Output;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The same stored pressure has to mean "the same fraction of full scale" on every backend, otherwise
/// switching from the VMulti pen to the virtual tablet silently moves every pressure threshold.
/// </summary>
public class PressureScaleTests
{
    [Fact]
    public void ZeroStaysZero()
    {
        Assert.Equal(0, PressureScale.ToTarget(0, 1023));
        Assert.Equal(0, PressureScale.ToTarget(0, 8191));
    }

    [Fact]
    public void FullScaleMeansFullScaleEverywhere()
    {
        Assert.Equal(1023, PressureScale.ToTarget(PressureScale.SourceMax, 1023));
        Assert.Equal(8191, PressureScale.ToTarget(PressureScale.SourceMax, 8191));
        Assert.Equal(255, PressureScale.ToTarget(PressureScale.SourceMax, 255));
    }

    [Fact]
    public void AQuarterOfFullScaleStaysAQuarterWithinOneStep()
    {
        var quarter = PressureScale.SourceMax / 4;

        // 1023 cannot represent a quarter exactly, so allow the single rounding step.
        Assert.InRange(PressureScale.ToTarget(quarter, 1023), 255, 256);
        Assert.Equal(quarter, PressureScale.ToTarget(quarter, 8191));
    }

    [Fact]
    public void OutOfRangeValuesAreClamped()
    {
        Assert.Equal(0, PressureScale.ToTarget(-100, 1023));
        Assert.Equal(1023, PressureScale.ToTarget(PressureScale.SourceMax + 5000, 1023));
    }

    [Fact]
    public void AZeroTargetRangeYieldsZero()
    {
        Assert.Equal(0, PressureScale.ToTarget(4095, 0));
    }

    [Fact]
    public void ScalingIsMonotonic()
    {
        var previous = -1;
        for (var stored = 0; stored <= PressureScale.SourceMax; stored += 137)
        {
            var scaled = PressureScale.ToTarget(stored, 1023);
            Assert.True(scaled >= previous, $"pressure {stored} mapped backwards");
            previous = scaled;
        }
    }
}
