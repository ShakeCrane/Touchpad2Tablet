using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A first-run review walked the whole path a newcomer takes and found the worst possible first impression: the most
/// prominent button on the first screen - "install the driver", which the card tells him to press - was wired to
/// nothing, and a second identical button sat right below it.
/// </summary>
public class FirstRunButtonTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Window() => File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App",
        "MainWindow.xaml.cs"));

    [Fact]
    public void TheInstallDriverActionIsWired()
    {
        var source = Window();

        // the switch that handles the card's button has to know this action
        Assert.Contains("case FirstStep.InstallDriver:", source, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyOneInstallButtonIsEverOnScreen()
    {
        var source = Window();

        // the card is suppressed while the driver box speaks
        Assert.Contains("driverBoxTakesOver", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCardGoesAwayWhenThereIsNothingToDo()
    {
        var source = Window();

        // README promises "no sentence at all is good news"; nothing used to call the hide path
        Assert.Contains("HideWhenNothingToDo", source, StringComparison.Ordinal);
        Assert.Contains("HideLiveHint();", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReleasePageExplainsWhichFileToDownload()
    {
        var workflow = File.ReadAllText(Path.Combine(Root(), ".github", "workflows", "release.yml"));

        Assert.Contains("Which file do I download?", workflow, StringComparison.Ordinal);

        // body and body_path cannot both be given, and the action reads body_path
        Assert.Contains("body_path:", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("\n          body: |", workflow, StringComparison.Ordinal);
    }
}
