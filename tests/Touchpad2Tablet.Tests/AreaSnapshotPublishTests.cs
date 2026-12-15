using System.Threading;
using System.Threading.Tasks;
using Touchpad2Tablet.Core.Mapping;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A concurrency review found the area snapshot could still tear: a seven-field struct is 48 bytes, and assigning it
/// is not one atomic operation, so a frame could be mapped with the new left edge and the old width - a silent jump
/// across the screen while dragging a slider.
/// </summary>
public class AreaSnapshotPublishTests
{
    [Fact]
    public void TheHolderReturnsWholeSnapshots()
    {
        var holder = new AreaSnapshotHolder(new AreaSnapshot(0, 0, 1, 1, false, false, 0));

        holder.Publish(new AreaSnapshot(0.25, 0.25, 0.5, 0.5, true, false, 15));

        var value = holder.Read();
        Assert.Equal(0.25, value.Left);
        Assert.Equal(0.5, value.Width);
        Assert.True(value.InvertX);
        Assert.Equal(15, value.RotationDegrees);
    }

    [Fact]
    public async Task AReaderNeverSeesAMixWhilePublishing()
    {
        var a = new AreaSnapshot(0, 0, 1, 1, false, false, 0);
        var b = new AreaSnapshot(0.5, 0.5, 0.5, 0.5, true, true, 45);
        var holder = new AreaSnapshotHolder(a);

        var stop = false;
        var mixed = 0;

        var reader = Task.Run(() =>
        {
            while (!Volatile.Read(ref stop))
            {
                var value = holder.Read();
                // every published snapshot is self-consistent: either the first one or the second one
                if (!(value.Equals(a) || value.Equals(b)))
                    Interlocked.Increment(ref mixed);
            }
        });

        for (var i = 0; i < 20000; i++)
            holder.Publish(i % 2 == 0 ? b : a);

        Volatile.Write(ref stop, true);
        await reader;

        Assert.Equal(0, mixed);
    }

    [Fact]
    public void TheSnapshotIsAReferenceTypeSoPublicationIsAtomic()
    {
        // a struct of this size cannot be swapped atomically; the type itself is the guarantee
        Assert.False(typeof(AreaSnapshot).IsValueType);
    }
}
