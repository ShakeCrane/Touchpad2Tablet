using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An upgrade review found the driver was never refreshed: the installer decided "already installed" from the registry
/// alone, and the app's repair button ran the same script, which then did nothing. The repair path had no way to say
/// "please reinstall".
/// </summary>
public class DriverRepairTests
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
    public void TheInstallerTakesARepairSwitch()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "install-virtual-tablet.ps1"));

        Assert.Contains("[switch]$Repair", script, StringComparison.Ordinal);
        Assert.Contains("pass -Repair to reinstall anyway", script, StringComparison.Ordinal);
    }

    [Fact]
    public void AWorkingDriverIsLeftAloneWithoutTheSwitch()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "install-virtual-tablet.ps1"));
        var guard = script.IndexOf("if ($Repair)", StringComparison.Ordinal);

        Assert.True(guard > 0);

        // the exit is inside the else, so a repair really goes on to install
        var after = script[guard..(guard + 400)];
        Assert.Contains("else", after, StringComparison.Ordinal);
        Assert.Contains("exit 0", after, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAppPassesTheSwitchWhenTheDriverDoesNotAnswer()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("VirtualTabletBackend.DriverUnresponsive ? \" -Repair\" : string.Empty", window,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheParameterListStaysValid()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "install-virtual-tablet.ps1"));

        // every parameter but the last needs a comma; this file was broken once by adding one without it
        Assert.Contains("[switch]$Uninstall,", script, StringComparison.Ordinal);
        Assert.Contains("[switch]$Check,", script, StringComparison.Ordinal);
    }
}
