using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A review found that unplugging the pad during capture left every surface saying "切到游戏等一两秒", while the code
/// deliberately refuses to start capture until the pad returns. The state existed in the report and nowhere else.
/// </summary>
public class DeviceRemovedSurfacesTests
{
    private static FirstStepAdvice Advice(bool removed) => FirstStep.Choose(
        driverMissing: false, backendIsTablet: true, deviceSelected: true, enumerationRan: true,
        capturing: false, foregroundApplication: "osu!lazer.exe", tipDownOnContact: true,
        foregroundMatchesRules: true, foregroundIsSelf: false, deviceRemoved: removed);

    [Fact]
    public void TheFirstStepSaysThePadIsGone()
    {
        var step = Advice(removed: true);

        Assert.Contains("触摸板已经断开", step.Sentence);
        Assert.DoesNotContain("一两秒", step.Sentence);
    }

    [Fact]
    public void ADetachedPadOutranksTheWhitelist()
    {
        // the same state used to be explained as "it is whitelisted, wait a second" - and waiting did nothing
        Assert.NotEqual(Advice(removed: false).Sentence, Advice(removed: true).Sentence);
        Assert.True(Advice(removed: true).Blocking);
    }

    [Fact]
    public void TheChecklistOpensWithTheDetachedRow()
    {
        var facts = new ChecklistFacts
        {
            DeviceRemoved = true,
            SelectedDeviceName = "pad",
            DeviceCount = 1,
            BackendIsTablet = true,
            DriverInstalled = true,
            ActivationMode = "Whitelist",
            ActivationModeLabel = "白名单",
            WhitelistCount = 3,
            ReceiverAlive = true,
            TipDownOnContact = true,
            SuppressNativeMouseMove = true
        };

        var first = ChecklistComposer.Compose(facts).First();

        Assert.Equal(2, first.Level);
        Assert.Contains("断开", first.Text);
    }

    [Fact]
    public void TheTrayTooltipNamesTheDetachedState()
    {
        var text = TrayTooltip.Build(capturing: false, emergencyPaused: false, outputConnected: true,
            foreground: "osu!", deviceRemoved: true);

        Assert.Contains("触摸板已断开", text);
        Assert.DoesNotContain("未在采集", text);
        Assert.True(text.Length <= TrayTooltip.MaxLength);
    }

    [Fact]
    public void TheWindowPassesTheStateToAllThreeSurfaces()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        var window = System.IO.File.ReadAllText(System.IO.Path.Combine(directory!.FullName, "src",
            "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("deviceRemoved: _deviceRemoved", window, System.StringComparison.Ordinal);
        Assert.Contains("DeviceRemoved = _deviceRemoved", window, System.StringComparison.Ordinal);
    }
}
