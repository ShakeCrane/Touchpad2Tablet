using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The hotkey verdict tells the player "pause from the tray menu when Ctrl+Alt+F12 is taken". The tray menu had no
/// such item, so the advice pointed at nothing - a message is only as good as the thing it names.
/// </summary>
public class TrayPauseTests
{
    private static string Window()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));
    }

    [Fact]
    public void TheTrayMenuCanPauseAndResumeMapping()
    {
        var source = Window();

        Assert.Contains("_trayPauseItem", source, StringComparison.Ordinal);
        Assert.Contains("暂停映射", source, StringComparison.Ordinal);
        Assert.Contains("恢复映射", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTrayItemChangesTheSameFlagAsTheHotkey()
    {
        var source = Window();
        var start = source.IndexOf("private void ToggleEmergencyPause()", StringComparison.Ordinal);
        Assert.True(start > 0, "ToggleEmergencyPause was not found");

        // the whole method, however long it grows - a fixed window silently stopped covering it
        var end = source.IndexOf("\n    private ", start + 10, StringComparison.Ordinal);
        var body = end > start ? source[start..end] : source[start..];

        // same static flag the hotkey flips, otherwise the two pause mechanisms would disagree
        Assert.Contains("TouchpadControl.Enabled = !TouchpadControl.Enabled", body, StringComparison.Ordinal);
        Assert.Contains("UpdateTrayPauseItem()", body, StringComparison.Ordinal);

        // pausing must actually lift the pen; the hotkey synthesised a frame to do it, the tray item did not
        Assert.Contains("ReleasePenNow()", body, StringComparison.Ordinal);
        Assert.Contains("UpdateActivationStatus()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCaptionIsRefreshedWheneverTheStateIsRendered()
    {
        var source = Window();

        // called from the activation status update, not only from the click handler
        Assert.True(source.Contains("HeaderReasonText.Text = DescribeActivationReason();\n        UpdateTrayPauseItem();",
                StringComparison.Ordinal)
            || source.Contains("DescribeActivationReason();\r\n        UpdateTrayPauseItem();", StringComparison.Ordinal),
            "the tray caption is not refreshed with the activation state");
    }
}
