using System;
using System.IO;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The release-risk review found the first screen calling "already outputting" whatever the capture state said - even
/// when no output backend was up at all, which is exactly the case where the player needs to be told something else.
/// </summary>
public class OutputLiveAdviceTests
{
    private static FirstStepAdvice DuringCapture(bool outputLive) => FirstStep.Choose(
        driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
        capturing: true, foregroundApplication: "osu!", tipDownOnContact: false,
        foregroundMatchesRules: true, foregroundIsSelf: false, deviceRemoved: false,
        osuInWhitelist: true, foregroundPath: @"C:\Games\osulazer\osu!.exe", outputLive: outputLive);

    [Fact]
    public void ReadingWithoutOutputIsNotCalledWorking()
    {
        var step = DuringCapture(outputLive: false);

        Assert.True(step.Blocking);
        Assert.Contains("笔没有输出", step.Sentence);
        Assert.Equal(FirstStep.OpenAdvanced, step.ActionId);
    }

    [Fact]
    public void WithOutputTheOrdinarySentenceStays()
    {
        var step = DuringCapture(outputLive: true);

        Assert.False(step.Blocking);
        Assert.DoesNotContain("笔没有输出", step.Sentence);
    }

    [Fact]
    public void TheWindowReportsWhetherThePenIsConnected()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        var window = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

        Assert.Contains("outputLive: _tablet is { IsRunning: true } || _vmultiOutput is not null", window,
            StringComparison.Ordinal);
    }
}
