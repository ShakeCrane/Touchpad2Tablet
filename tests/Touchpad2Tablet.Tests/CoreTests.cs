using Touchpad2Tablet.Core.Mapping;
using Touchpad2Tablet.Core.Output;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class AreaMapperTests
{
    // The same four configurations the hardware probe checks, expressed as expectations a reader can verify by
    // thinking about what the setting means rather than by re-reading the implementation.
    [Theory]
    [InlineData(0.10, 0.10, 0, 0, 1, 1, false, false, 0, 0.10, 0.10)]        // identity
    [InlineData(0.75, 0.25, 0.5, 0, 0.5, 1, false, false, 0, 0.50, 0.25)]    // right-hand area: its left edge
    [InlineData(0.10, 0.25, 0, 0, 1, 1, true, false, 0, 0.90, 0.25)]         // inverted X mirrors in place
    [InlineData(0.10, 0.10, 0, 0, 1, 1, false, false, 180, 0.90, 0.90)]      // 180 degrees swaps the corners
    public void RegionAndTransformCombinationsMapAsTheirNamesSay(
        double nx, double ny,
        double left, double top, double width, double height,
        bool invertX, bool invertY, double rotation,
        double expectedX, double expectedY)
    {
        var mapping = new AreaMapping(left, top, width, height, invertX, invertY, rotation);
        var (x, y) = AreaMapper.Map(nx, ny, mapping);

        Assert.Equal(expectedX, x, 2);
        Assert.Equal(expectedY, y, 2);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 1, 1, 1)]
    [InlineData(0.5, 0.5, 0.5, 0.5)]
    [InlineData(0.25, 0.75, 0.25, 0.75)]
    public void FullAreaIsIdentity(double nx, double ny, double ex, double ey)
    {
        var (x, y) = AreaMapper.Map(nx, ny, new AreaMapping());
        Assert.Equal(ex, x, 6);
        Assert.Equal(ey, y, 6);
    }

    [Fact]
    public void CroppedAreaStretchesToFullOutput()
    {
        // Right half of the device fills the whole screen.
        var mapping = new AreaMapping(Left: 0.5, Top: 0, Width: 0.5, Height: 1);
        var (left, _) = AreaMapper.Map(0.5, 0.5, mapping);
        var (right, _) = AreaMapper.Map(1.0, 0.5, mapping);
        Assert.Equal(0, left, 6);
        Assert.Equal(1, right, 6);
    }

    [Fact]
    public void PointsOutsideTheAreaAreClamped()
    {
        var mapping = new AreaMapping(Left: 0.25, Top: 0.25, Width: 0.5, Height: 0.5);
        var (x, y) = AreaMapper.Map(0, 0, mapping);
        Assert.Equal(0, x, 6);
        Assert.Equal(0, y, 6);
        var (x2, y2) = AreaMapper.Map(1, 1, mapping);
        Assert.Equal(1, x2, 6);
        Assert.Equal(1, y2, 6);
    }

    [Fact]
    public void InvertSwapsTheAxis()
    {
        var mapping = new AreaMapping(InvertX: true);
        var (x, y) = AreaMapper.Map(0.2, 0.3, mapping);
        Assert.Equal(0.8, x, 6);
        Assert.Equal(0.3, y, 6);

        mapping = new AreaMapping(InvertY: true);
        (x, y) = AreaMapper.Map(0.2, 0.3, mapping);
        Assert.Equal(0.2, x, 6);
        Assert.Equal(0.7, y, 6);
    }

    [Fact]
    public void RotationSwapsAxesAtNinetyDegrees()
    {
        var mapping = new AreaMapping(RotationDegrees: 90);
        var (x, y) = AreaMapper.Map(1, 0.5, mapping);
        // Rotating +90 degrees about the centre moves the right edge to the bottom edge.
        Assert.Equal(0.5, x, 6);
        Assert.Equal(1.0, y, 6);
    }

    [Theory]
    [InlineData(-5, -5, 500, 500)]
    [InlineData(99, 99, 0, 0)]
    public void CorruptSettingsCannotDivideByZero(double left, double top, double width, double height)
    {
        var mapping = new AreaMapping(left, top, width, height);
        var (x, y) = AreaMapper.Map(0.5, 0.5, mapping);
        Assert.InRange(x, 0, 1);
        Assert.InRange(y, 0, 1);
    }
}

public class VMultiProtocolTests
{
    [Fact]
    public void PenReportMatchesTheSignedDescriptorLayout()
    {
        // Golden bytes: report id 5, flags, X, Y, pressure, tiltX, tiltY (10 bytes total).
        var report = VMultiProtocol.BuildDigitizerReport(
            0x1234, 0x5678, VMultiProtocol.InRange | VMultiProtocol.TipSwitch, 0x1FFF, 5, -3);

        Assert.Equal(10, report.Length);
        Assert.Equal(0x05, report[0]);
        Assert.Equal(0x03, report[1]);
        Assert.Equal(0x34, report[2]);
        Assert.Equal(0x12, report[3]);
        Assert.Equal(0x78, report[4]);
        Assert.Equal(0x56, report[5]);
        Assert.Equal(0xFF, report[6]);
        Assert.Equal(0x1F, report[7]);
        Assert.Equal(0x05, report[8]);
        Assert.Equal(0xFD, report[9]);
    }

    [Fact]
    public void ControlWrapperUsesReportId0X40AndDeclaresPayloadLength()
    {
        var inner = VMultiProtocol.BuildDigitizerReport(1, 2, VMultiProtocol.InRange);
        var control = VMultiProtocol.WrapControlReport(inner);

        Assert.Equal(VMultiProtocol.ControlReportLength, control.Length);
        Assert.Equal(0x40, control[0]);
        Assert.Equal(inner.Length, control[1]);
        Assert.Equal(inner, control[2..(2 + inner.Length)]);
        // Everything after the payload must be zero padding.
        Assert.All(control[(2 + inner.Length)..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void ReleaseReportHasNoButtonsAndNoPressure()
    {
        var report = VMultiProtocol.BuildPenReleaseReport(10, 20);
        Assert.Equal(0x40, report[0]);
        Assert.Equal(0x05, report[2]);
        Assert.Equal(0x00, report[3]);      // no tip switch, no in range
        Assert.Equal(0x00, report[8]);      // pressure low
        Assert.Equal(0x00, report[9]);      // pressure high
    }

    [Fact]
    public void TipDownReportSetsTipSwitchInRangeAndConfidence()
    {
        var report = VMultiProtocol.BuildPenReport(100, 200, tipDown: true, pressure: 512);
        const int flagsIndex = 3;
        Assert.Equal(
            VMultiProtocol.InRange | VMultiProtocol.InRangeAlt | VMultiProtocol.Confidence | VMultiProtocol.TipSwitch,
            report[flagsIndex]);
    }

    [Fact]
    public void OversizedInnerReportIsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => VMultiProtocol.WrapControlReport(new byte[64]));
    }
}
