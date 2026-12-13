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

    [Fact]
    public void TheFieldIsDeclaredOnce()
    {
        var source = Window();

        Assert.Equal(1, source.Split("private int _frameGeneration;").Length - 1);
    }
}
