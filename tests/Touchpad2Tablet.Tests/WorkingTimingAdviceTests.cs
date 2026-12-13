using System;
using System.IO;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The release-risk review found the first screen claiming "switch to osu! and it will work" regardless of the working
/// timing - which is false under "always off" and under a blacklist.
/// </summary>
public class WorkingTimingAdviceTests
{
    private static FirstStepAdvice Self(bool modeAllows) => FirstStep.Choose(
        driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
        capturing: false, foregroundApplication: null, tipDownOnContact: true,
        foregroundMatchesRules: true, foregroundIsSelf: true, deviceRemoved: false,
        osuInWhitelist: true, foregroundPath: null, modeAllowsActivation: modeAllows,
        activationModeLabel: "总是关闭");

    [Fact]
    public void AWorkingTimingThatNeverStartsSaysSo()
    {
        var step = Self(modeAllows: false);

        Assert.True(step.Blocking);
        Assert.Contains("不会自动工作", step.Sentence);
        Assert.Contains("总是关闭", step.Sentence);
        Assert.Equal(FirstStep.OpenAdvanced, step.ActionId);
    }

    [Fact]
    public void AWorkingTimingThatStartsKeepsThePlainSentence()
    {
        var step = Self(modeAllows: true);

        Assert.False(step.Blocking);
        Assert.Contains("现在切到 osu! 就会生效", step.Sentence);
    }

    [Fact]
    public void TheWindowPassesTheMode()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        var window = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

        // the advice can only be right if the mode reaches it
        Assert.Contains("modeAllowsActivation:", window, StringComparison.Ordinal);
        Assert.Contains("activationModeLabel: DescribeActivationMode()", window, StringComparison.Ordinal);
    }
}
