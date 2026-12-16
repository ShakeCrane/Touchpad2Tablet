using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A concurrency review found the most dangerous spot in the program: the frame handler had no session identity.
/// Stopping intentionally leaves an unresponsive reader running when Join times out, and that abandoned thread could
/// drive the pen of the session that replaced it - including tearing down a healthy session.
/// </summary>
public class FrameGenerationTests
{
    private static string Window()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));
    }

    [Fact]
    public void EachSessionStampsItsHandlers()
    {
        var source = Window();

        Assert.Contains("Interlocked.Increment(ref _frameGeneration)", source, StringComparison.Ordinal);
        Assert.Contains("_receiver.Frame += frame => Receiver_Frame(frame, generation)", source,
            StringComparison.Ordinal);
        Assert.Contains("_receiver.Error += error => Receiver_Error(error, generation)", source,
            StringComparison.Ordinal);
        Assert.Contains("_receiver.Removed += () => Receiver_Removed(generation)", source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AllThreeHandlersCheckIt()
    {
        var source = Window();
        var checks = source.Split("if (generation != Volatile.Read(ref _frameGeneration))").Length - 1;

        Assert.True(checks >= 3, $"only {checks} handlers check the generation");
    }

    [Theory]
    [InlineData("output!.SendPen(", "UpdateGate(gateMapped)")]
    [InlineData("output?.Release();", "_mouseGate?.ReleasePen();")]
    public void DelayedOutputMustRevalidateBeforePublishing(string operation, string effect)
    {
        var source = Window();
        var start = source.IndexOf("private void Receiver_FrameCore(", StringComparison.Ordinal);
        var write = source.IndexOf(operation, start, StringComparison.Ordinal);
        var publish = source.IndexOf(effect, write, StringComparison.Ordinal);
        var completion = source[write..publish];
        Assert.Contains("lock (_frameStateLock)", completion);
        Assert.Contains("generation != _frameGeneration", completion);
        var stop = source.IndexOf("private void StopCapture()", StringComparison.Ordinal);
        var reset = source.IndexOf("_pendingPreview = null", stop, StringComparison.Ordinal);
        Assert.Contains("lock (_frameStateLock)", source[stop..reset]);
        Assert.Contains("Interlocked.Increment(ref _frameGeneration)", source[stop..reset]);
    }

    [Fact]
    public void TheFieldIsDeclaredOnce()
    {
        var source = Window();

        Assert.Equal(1, source.Split("private int _frameGeneration;").Length - 1);
    }
}
