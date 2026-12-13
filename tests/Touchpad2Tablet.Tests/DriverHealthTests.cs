using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A crash-recovery review found the worst repair dead end: with the driver's file present but its service stopped, the
/// installer said "already installed" and the interface kept claiming everything was fine - so the one button that could
/// have repaired it was hidden, and the only remaining advice was "reinstall".
/// </summary>
public class DriverHealthTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void TheInstallerOnlySkipsWhenTheDriverIsRunning()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "install-virtual-tablet.ps1"));

        // the old form was `if ($state.UsbipExe -and $state.DriverPresent)` - a stopped service counted as installed
        Assert.Contains("$state.DriverRunning", script, StringComparison.Ordinal);
        Assert.Contains("the driver files are present but the service is not running; repairing", script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheInterfaceAsksWhetherTheDriverAnswers()
    {
        var backend = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "VirtualTabletBackend.cs"));
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("public static bool DriverUnresponsive", backend, StringComparison.Ordinal);
        Assert.Contains("VirtualTabletBackend.DriverUnresponsive", window, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryPlaceThatDecidesUsesTheSameRule()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
        var rule = "VirtualTabletBackend.ClientPath is null || VirtualTabletBackend.DriverUnresponsive";

        Assert.True(window.Split(rule).Length - 1 >= 2, "the rule should be used wherever the driver is judged");

        // and nothing may still ask only about the file: that was the bug
        var partial = window.Split("VirtualTabletBackend.ClientPath is null").Length - 1;
        var full = window.Split(rule).Length - 1;
        Assert.Equal(full, partial);
    }
}
