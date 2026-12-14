using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A high-DPI review found the algorithms were DPI-independent but the shell was not: a 940x700 minimum does not fit a
/// 1366x768 screen at 150% (910x512 DIPs) or a 1080p screen at 200% (960x540), and every page disabled horizontal
/// scrolling, so the right-hand sliders were unreachable by any pointer.
/// </summary>
public class ScaledDisplayTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Xaml() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

    [Fact]
    public void TheWindowCanShrinkIntoAScaledDisplay()
    {
        var xaml = Xaml();

        // 1366x768 at 150% leaves 910x512 DIPs; the floor used to be 940x700
        Assert.Contains("MinWidth=\"720\"", xaml, StringComparison.Ordinal);
        Assert.Contains("MinHeight=\"520\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void NoPageClipsContentThatDoesNotFit()
    {
        var xaml = Xaml();

        Assert.DoesNotContain("HorizontalScrollBarVisibility=\"Auto\"", xaml, StringComparison.Ordinal);
        Assert.Contains("Modes_SizeChanged", xaml);
        Assert.Equal(4, xaml.Split("Columns_SizeChanged").Length - 1);
    }

    [Fact]
    public void TheAreaSlidersAreNamedForAssistiveTechnology()
    {
        var xaml = Xaml();

        foreach (var slider in new[] { "AreaLeftSlider", "AreaTopSlider", "AreaWidthSlider", "AreaHeightSlider" })
            Assert.Contains($"x:Name=\"{slider}\"", xaml, StringComparison.Ordinal);

        Assert.True(xaml.Split("AutomationProperties.Name=").Length - 1 >= 4);
    }

    [Fact]
    public void TheFaintGreyIsReadable()
    {
        var styles = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "Styles.xaml"));

        // #7B7B7B on the two page backgrounds measured 4.32:1 and 4.11:1, both under the 4.5:1 floor
        Assert.DoesNotContain("Color=\"#7B7B7B\"", styles, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogNamesTheDpiOfTheWindowItRunsOn()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
        var interop = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Input",
            "PointerInterop.cs"));

        Assert.Contains("PointerInterop.WindowDpi(", window, StringComparison.Ordinal);
        Assert.Contains("GetDpiForWindow", interop, StringComparison.Ordinal);
    }
}
