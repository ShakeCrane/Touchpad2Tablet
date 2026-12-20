using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The verification guide tells a player which buttons to press. A guide that names a button the window does not have
/// is worse than no guide - it makes people think they installed the wrong build.
/// </summary>
public class GuideNamesMatchTheWindowTests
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

    private static string Guide() =>
        File.ReadAllText(Path.Combine(Root(), "docs", "QUICK-VERIFY.md"));

    /// <summary>Every caption a verdict action can show.</summary>
    private static List<string> ActionCaptions()
    {
        var ids = new[]
        {
            Actions.ResumeInput, Actions.RescanDevices, Actions.StartTouchTest, Actions.SwitchToTablet,
            Actions.SwitchToVirtualPen, Actions.OpenReport, Actions.CopyDiagnoseSummary
        };

        return ids.SelectMany(id => new[]
        {
            Actions.Label(id, driverInstalled: true),
            Actions.Label(id, driverInstalled: false)
        }).Select(label => label ?? throw new InvalidOperationException("Missing action label")).Distinct().ToList();
    }

    [Fact]
    public void EveryActionCaptionIsReproducible()
    {
        var captions = ActionCaptions();

        Assert.NotEmpty(captions);
        Assert.All(captions, caption => Assert.False(string.IsNullOrWhiteSpace(caption)));
    }

    [Fact]
    public void TheTouchTestHasOneNameEverywhere()
    {
        var xaml = Xaml();
        var caption = Actions.Label(Actions.StartTouchTest, driverInstalled: true);

        // the static button and the verdict button must be the same words
        Assert.Contains($"Content=\"{{loc:Tr '{caption}'}}\"", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGuideDoesNotUseTheOlderModeNames()
    {
        var guide = Guide();

        Assert.DoesNotContain("「始终关闭」", guide);
        Assert.DoesNotContain("「始终开启」", guide);
        Assert.Contains("「总是关闭」", guide, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryButtonTheGuideNamesExistsInTheWindow()
    {
        var guide = Guide();
        var xaml = Xaml();
        var captions = ActionCaptions();

        var quoted = Regex.Matches(guide, "「([^」]{2,12})」").Select(m => m.Groups[1].Value).Distinct();

        // page names, card names and section names are not buttons; only check the ones that look like a control
        var buttonLike = quoted.Where(name => name.EndsWith("测试") || name.EndsWith("设备") || name.EndsWith("报告")
                                              || name.EndsWith("结论") || name.EndsWith("驱动") || name.EndsWith("检查")
                                              || name.EndsWith("切换") || name.EndsWith("虚拟笔"));

        foreach (var name in buttonLike)
        {
            // No hand-written allow-list: a name passes only if the window has it or an action caption is exactly it.
            // (The list that used to sit here let four names through even after they were deleted from the window.)
            var inWindow = xaml.Contains(name, StringComparison.Ordinal) || captions.Contains(name);

            Assert.True(inWindow, $"the guide names a control that does not exist: 「{name}」");
        }
    }
}
