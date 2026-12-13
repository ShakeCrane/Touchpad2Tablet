using System;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The frame thread used to write the log synchronously behind a lock the UI thread also took, so a slow disk showed
/// up as a stutter in the pen. The buffer between them has to be bounded and order-preserving.
/// </summary>
public class LogBufferTests
{
    [Fact]
    public void LinesComeBackInOrder()
    {
        var buffer = new LogBuffer(10);
        buffer.Add("one");
        buffer.Add("two");
        buffer.Add("three");

        Assert.Equal(new[] { "one", "two", "three" }, buffer.Drain());
    }

    [Fact]
    public void DrainingEmptiesTheBuffer()
    {
        var buffer = new LogBuffer(10);
        buffer.Add("one");

        Assert.Single(buffer.Drain());
        Assert.Equal(0, buffer.Count);
        Assert.Empty(buffer.Drain());
    }

    [Fact]
    public void AFailedDiskDropsTheOldestLinesInsteadOfGrowing()
    {
        var buffer = new LogBuffer(3);
        for (var i = 0; i < 10; i++)
            buffer.Add(i.ToString());

        var lines = buffer.Drain();

        // the newest lines survive: they describe what happened last
        Assert.Equal(new[] { "7", "8", "9" }, lines);
        Assert.Equal(7, buffer.Dropped);
        Assert.True(buffer.Count <= 3);
    }

    [Fact]
    public void TheDroppedCountSurvivesADrain()
    {
        var buffer = new LogBuffer(1);
        buffer.Add("a");
        buffer.Add("b");
        buffer.Drain();

        // the count is a lifetime total, so the log can say "N lines dropped" once
        Assert.Equal(1, buffer.Dropped);
    }

    [Fact]
    public void AnEmptyBufferDrainsToNothing()
    {
        Assert.Empty(new LogBuffer().Drain());
    }
}
