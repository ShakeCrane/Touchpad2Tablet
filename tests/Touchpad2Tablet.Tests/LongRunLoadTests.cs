using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A performance review found three sources of steady load that only show up after hours of use: a render short
/// circuit that switched itself off on machines with no pad, a full device enumeration four times a second, and a
/// trace line that wrote to disk once per empty frame. These hold the fixes.
/// </summary>
public class LongRunLoadTests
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
    public void TheFourHzRenderCanSkipWithoutADevice()
    {
        var source = Window();

        // the old guard was "&& SelectedDevice is not null", so a machine that never recognised a pad repainted
        // the whole page four times a second, forever
        Assert.DoesNotContain("current == _renderedStatus && SelectedDevice is not null", source);
        Assert.Contains("_renderedDeviceName == (SelectedDevice?.Name ?? string.Empty)", source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheSweepingDeviceEnumerationHappensOncePerRenderedChecklist()
    {
        var source = Window();

        // composing the facts must not enumerate every HID device when the result will be thrown away
        Assert.Contains("ForeignPen = null", source, StringComparison.Ordinal);
        Assert.Contains("facts with { ForeignPen = FindForeignPen() }", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePerFrameTraceLineIsThrottled()
    {
        var source = Window();

        Assert.Contains("NoteTraceThrottled()", source, StringComparison.Ordinal);
        Assert.Contains("Volatile.Read(ref _lastTraceLogMs)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDisplayEventIsUnsubscribedOnExit()
    {
        var source = Window();

        Assert.Contains("SystemEvents.DisplaySettingsChanged -= MainWindow_DisplaySettingsChanged", source,
            StringComparison.Ordinal);
    }
}
