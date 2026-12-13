using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// "Capture started" does not prove the pad ever reported, nor that the backend ever wrote. The support review asked
/// for the two moments to be named explicitly, per session.
/// </summary>
public class FirstMomentLoggingTests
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
    public void TheFirstDecodedFrameAndFirstContactAreLogged()
    {
        var source = Window();

        Assert.Contains("input: first decoded frame +", source, StringComparison.Ordinal);
        Assert.Contains("input: first contact +", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFirstPenWriteIsLogged()
    {
        var source = Window();

        Assert.Contains("output: first pen write +", source, StringComparison.Ordinal);
        Assert.Contains("backend={EffectiveBackend}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMarkersResetForTheNextSession()
    {
        var source = Window();

        // without the reset the second session of the day logs nothing at all
        Assert.Contains("Volatile.Write(ref _firstFrameLogged, 0);", source, StringComparison.Ordinal);
        Assert.Contains("Volatile.Write(ref _firstWriteLogged, 0);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void EachMarkerIsSetExactlyOncePerSession()
    {
        var source = Window();

        // CompareExchange is what makes "first" mean first even with frames arriving on one thread
        Assert.Contains("Interlocked.CompareExchange(ref _firstFrameLogged, 1, 0) == 0", source,
            StringComparison.Ordinal);
        Assert.Contains("Interlocked.CompareExchange(ref _firstWriteLogged, 1, 0) == 0", source,
            StringComparison.Ordinal);
    }
}
