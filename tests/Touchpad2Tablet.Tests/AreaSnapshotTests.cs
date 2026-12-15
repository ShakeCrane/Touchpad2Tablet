using AsusTouchpad;
using Touchpad2Tablet.Core.Mapping;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The area is four numbers plus three transforms. They must reach the frame path as one value: choosing an aspect
/// preset writes all four, and a frame that read half of the change would jump across the screen once.
/// </summary>
public class AreaSnapshotTests
{
    [Fact]
    public void AMappingBuiltFromASnapshotMatchesTheNumbersInIt()
    {
        var snapshot = new AreaSnapshot(0.1, 0.2, 0.5, 0.25, InvertX: true, InvertY: false, RotationDegrees: 90);

        var mapping = snapshot.ToMapping();

        Assert.Equal(0.1, mapping.Left, 6);
        Assert.Equal(0.2, mapping.Top, 6);
        Assert.Equal(0.5, mapping.Width, 6);
        Assert.Equal(0.25, mapping.Height, 6);
        Assert.True(mapping.InvertX);
        Assert.False(mapping.InvertY);
        Assert.Equal(90, mapping.RotationDegrees, 6);
    }

    [Fact]
    public void TheSnapshotIsAValueSoReplacingItIsAtomicForReaders()
    {
        var first = new AreaSnapshot(0.0, 0.0, 1.0, 1.0, false, false, 0);
        var second = first with { Left = 0.5, Width = 0.5 };

        // records copy: mutating one must not rewrite the other that a frame may still be reading
        Assert.Equal(0.0, first.Left, 6);
        Assert.Equal(0.5, second.Left, 6);
        Assert.Equal(0.5, second.ToMapping().Left);
        Assert.Equal(1, first.ToMapping().Width);
    }

    [Fact]
    public async Task MappingAStreamReusesThePublishedSettings()
    {
        var holder = new AreaSnapshotHolder(new AreaSnapshot(0.1, 0.25, 0.5, 0.6, true, false, 15));
        double sum = 0;
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (var i = 0; i < 10_000; i++)
                sum += AreaMapper.Map(i / 10000d, 0.5, holder.Read().ToMapping()).X;
        });
        Assert.InRange(sum, 1, 59999);
    }

    [Fact]
    public void AMappedPointFollowsTheSnapshotItWasGiven()
    {
        var point = new TouchPoint(1, 32768, 32768);
        var full = new AreaSnapshot(0, 0, 1, 1, false, false, 0);
        var rightHalf = new AreaSnapshot(0.5, 0, 0.5, 1, false, false, 0);

        var a = AreaMapper.Map(point.X / 65535d, point.Y / 65535d, full.ToMapping());
        var b = AreaMapper.Map(point.X / 65535d, point.Y / 65535d, rightHalf.ToMapping());

        Assert.NotEqual(a.X, b.X, 3);
        Assert.Equal(a.Y, b.Y, 3);
    }
}
