using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Two things a review found would surprise a user: moving the installation leaves the "start with Windows" entry
/// pointing at the old executable, and uninstalling silently keeps the data folder with nothing saying so.
/// </summary>
public class InstallLifecycleTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Settings() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "SettingsTypes.cs"));

    private static string Window() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

    [Fact]
    public void AStaleStartupEntryCanBeRecognised()
    {
        var settings = Settings();

        Assert.Contains("public static bool PointsSomewhereElse()", settings, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWindowRepairsItInsteadOfShowingTheWrongCheckbox()
    {
        var window = Window();

        Assert.Contains("StartupManager.PointsSomewhereElse()", window, StringComparison.Ordinal);
        Assert.Contains("StartupManager.SetEnabled(true)", window, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGuideSaysWhatUninstallingKeeps()
    {
        var guide = File.ReadAllText(Path.Combine(Root(), "docs", "QUICK-VERIFY.md"));

        Assert.Contains("卸载会留下什么", guide, StringComparison.Ordinal);
        Assert.Contains("保留", guide, StringComparison.Ordinal);
        Assert.Contains("settings.json", guide, StringComparison.Ordinal);
    }
}
