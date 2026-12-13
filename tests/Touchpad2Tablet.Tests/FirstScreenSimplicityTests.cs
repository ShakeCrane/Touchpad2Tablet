using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A first-time player reported the driver step twice: the step card and the orange box both appeared with a button
/// called "安装驱动", and the box explained itself in package names. These hold the fixes.
/// </summary>
public class FirstScreenSimplicityTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Window() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

    private static string Xaml() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

    [Fact]
    public void OnlyOneOfTheTwoDriverCardsIsEverOnScreen()
    {
        var source = Window();

        // the step card is hidden exactly when the orange box is shown
        Assert.Contains("NextStepCard.Visibility = promptShown ? Visibility.Collapsed : Visibility.Visible",
            source, StringComparison.Ordinal);
        Assert.Contains("DriverPromptBox.Visibility = promptShown ? Visibility.Visible : Visibility.Collapsed",
            source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOrangeBoxDoesNotNameTheDriverPackage()
    {
        var xaml = Xaml();

        Assert.DoesNotContain("USB/IP", xaml);
        Assert.DoesNotContain("BSD-2-Clause", xaml);
    }

    [Fact]
    public void TheOrangeBoxAnswersTheTwoQuestionsAPlayerActuallyHas()
    {
        var xaml = Xaml();

        Assert.Contains("不读游戏内存", xaml, StringComparison.Ordinal);
        Assert.Contains("游戏里一点反应都没有", xaml, StringComparison.Ordinal);
        Assert.Contains("能看到触点", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void TheReadmePointsAtControlsThatExist()
    {
        var readme = File.ReadAllText(Path.Combine(Root(), "README.md"));

        // each of these is a card title the player can find on screen
        Assert.Contains("「映射区域」", readme, StringComparison.Ordinal);
        Assert.Contains("「工作时机」", readme, StringComparison.Ordinal);
        Assert.Contains("「笔输出行为」", readme, StringComparison.Ordinal);

        // and the names that never existed are gone from the guidance
        Assert.DoesNotContain("打开「转换范围」", readme);
        Assert.DoesNotContain("「运行模式」保持", readme);
    }
}
