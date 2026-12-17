using Touchpad2Tablet.Core.Diagnostics;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class OutputAccountingTests
{
    [Theory]
    [InlineData("vmulti", 8, 9, true, false)]
    [InlineData("tablet", 8, 9, false, true)]
    [InlineData("tablet", 0, 0, false, false)]
    [InlineData("vmulti", 0, 0, false, false)]
    public void DraftIncludesOnlyRelevantExceptions(string backend, long repeats, long drops, bool showRepeats, bool showDrops)
    {
        var facts = new DiagnosticFacts { Capturing = true, OutputBackend = "tablet", EffectiveBackend = backend,
            PenWrites = 4, UnchangedPenFrames = repeats, TabletQueueDrops = drops };
        string Draft(DiagnosticFacts f) => Uri.UnescapeDataString(IssueDraft.Build(new Version(1, 27), 26100,
            null, null, f, true, false, "capture"));
        var draft = Draft(facts);
        Assert.Contains("writes=4", draft);
        Assert.Equal(showRepeats, draft.Contains("unchanged=8"));
        Assert.Equal(showDrops, draft.Contains("queueDrops=9"));
        var idle = Draft(facts with { Capturing = false });
        Assert.DoesNotContain("unchanged=", idle);
        Assert.DoesNotContain("queueDrops=", idle);
    }

    [Fact]
    public async Task BackloggedTabletPublishesWithoutAllocatingAndPreservesNewestReports()
    {
        var state = new VirtualTabletState();
        await AllocationCheck.AssertSteadyStateAsync(() =>
        {
            for (ushort i = 0; i < 10000; i++) state.Publish(i, i, true, i);
        });
        Assert.Equal(60000 - VirtualTabletState.MaxPendingReports, state.DroppedCount);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        for (ushort i = 10000 - VirtualTabletState.MaxPendingReports; i < 10000; i++)
            Assert.Equal(TabletPenReport.Build(i, i, true, i), await state.WaitForReportAsync(timeout.Token));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(24)]
    public async Task ProducerAndConsumerCannotAlterTheCurrentReport(int size)
    {
        var state = new VirtualTabletState();
        var bytes = Enumerable.Range(1, size).Select(i => (byte)i).ToArray();
        var original = bytes.ToArray();
        state.PublishReport(bytes);
        Array.Clear(bytes);
        var read = await state.WaitForReportAsync(CancellationToken.None);
        Assert.Equal(original, read);
        Array.Clear(read);
        Assert.Equal(original, state.CurrentReport);
    }

    [Fact]
    public async Task MultipleReadersShareOneWakeupWithoutLosingReports()
    {
        var state = new VirtualTabletState();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var readers = Enumerable.Range(0, 8).Select(_ => state.WaitForReportAsync(timeout.Token)).ToArray();
        for (byte i = 0; i < 8; i++) state.PublishReport(new byte[] { i });
        var result = await Task.WhenAll(readers);
        Assert.Equal(Enumerable.Range(0, 8), result.Select(bytes => (int)bytes[0]).Order());
        Assert.Equal(0, state.DroppedCount);
    }
}
