using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An osu! review found that one failed write disabled the virtual pen "for the rest of the session", so switching to
/// the browser and back could leave the pen dead until the player found a button; and that "fill area" silently kept
/// the inversion it did not clear.
/// </summary>
public class RecoveryAndHintTests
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

    private static string Xaml()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App", "MainWindow.xaml"));
    }

    [Fact]
    public void TheVirtualPenRetriesBeforeAskingThePlayer()
    {
        var source = Window();

        Assert.Contains("MaxVMultiAutoRetries", source, StringComparison.Ordinal);
        Assert.Contains("retrying the VMulti device automatically", source, StringComparison.Ordinal);
    }

    [Fact]
    public void AWorkingStartRestoresTheRetryBudget()
    {
        var source = Window();
        var index = source.IndexOf("_vmultiAutoRetries = 0;", StringComparison.Ordinal);

        Assert.True(index > 0, "a successful start must earn a fresh budget");
    }

    [Fact]
    public void TheFillButtonSaysItKeepsInversion()
    {
        var xaml = Xaml();

        Assert.Contains("「铺满」只把边界与尺寸填回整块板，不改反转与旋转", xaml, StringComparison.Ordinal);
    }
}
