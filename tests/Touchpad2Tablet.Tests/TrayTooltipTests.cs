using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Hovering the tray icon is the cheapest way to ask "is it working right now". The tooltip used to answer with the
/// product name, which the player already knew from hovering it.
/// </summary>
public class TrayTooltipTests
{
    [Fact]
    public void WorkingSaysSo()
    {
        var text = TrayTooltip.Build(capturing: true, emergencyPaused: false, outputConnected: true, "osu!.exe");

        Assert.Contains("工作中", text);
        Assert.Contains("osu!.exe", text);
        Assert.StartsWith("Touchpad2Tablet", text);
    }

    [Fact]
    public void AnEmergencyPauseSaysHowToUndoIt()
    {
        var text = TrayTooltip.Build(true, emergencyPaused: true, outputConnected: true, null);

        Assert.Contains("已暂停", text);
        Assert.Contains("Ctrl+Alt+F12", text);
    }

    [Fact]
    public void PreviewOnlyIsNotCalledWorking()
    {
        var text = TrayTooltip.Build(true, false, outputConnected: false, "osu!.exe");

        Assert.Contains("仅预览", text);
        Assert.DoesNotContain("工作中", text);
    }

    [Fact]
    public void NotCapturingSaysSoEvenIfTheBackendIsUp()
    {
        var text = TrayTooltip.Build(false, false, outputConnected: true, "explorer.exe");

        Assert.Contains("未在采集", text);
    }

    [Fact]
    public void TheTextStaysShortEnoughForTheShell()
    {
        var text = TrayTooltip.Build(true, false, true,
            "SomeExtremelyLongGameExecutableName-Win64-Shipping.exe");

        Assert.True(text.Length <= TrayTooltip.MaxLength, $"tooltip is {text.Length} characters");
        Assert.EndsWith("…", text);
    }

    [Fact]
    public void AShortTooltipIsNotTruncated()
    {
        var text = TrayTooltip.Build(true, false, true, "osu!.exe");

        Assert.DoesNotContain("…", text);
    }
}
