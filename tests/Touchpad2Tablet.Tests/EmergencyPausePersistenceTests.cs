using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The activation review found the emergency brake was cancelled by housekeeping: every "stop capture" ended with
/// <c>TouchpadControl.Enabled = true</c>, so switching backends or refreshing devices silently undid a pause the player
/// had asked for - and the log then blamed a hotkey nobody pressed.
/// </summary>
public class EmergencyPausePersistenceTests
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
    public void StoppingCaptureDoesNotForceInputBackOn()
    {
        var source = Window();

        // the only legitimate re-enables are the resume action and the touch-test path
        var enables = Regex.Matches(source, @"TouchpadControl\.Enabled = true");
        Assert.True(enables.Count <= 2, $"input is force-enabled in {enables.Count} places");

        Assert.DoesNotContain("Volatile.Write(ref _firstWriteLogged, 0);\n        TouchpadControl.Enabled = true;",
            source.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheReasonForNotForcingItIsWrittenDown()
    {
        var source = Window();

        Assert.Contains("Deliberately NOT setting TouchpadControl.Enabled here", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogDoesNotBlameTheHotkeyForOtherPauses()
    {
        var source = Window();

        Assert.DoesNotContain("touchpad mapping paused (Ctrl+Alt+F12)", source, StringComparison.Ordinal);
    }
}
