using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The tray's "退出" item sits one small click away from "打开", and quitting during play ends the pen mid-song.
/// Asking only while capture is running keeps an intentional quit out of the way of a prompt.
/// </summary>
public class QuitConfirmationTests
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

    private static string MethodBody(string signature)
    {
        var source = Window();
        var start = source.IndexOf(signature, StringComparison.Ordinal);
        Assert.True(start > 0, signature + " was not found");

        var depth = 0;
        var started = false;
        for (var index = start; index < source.Length; index++)
        {
            if (source[index] == '{')
            {
                depth++;
                started = true;
            }
            else if (source[index] == '}')
            {
                depth--;
                if (started && depth == 0)
                    return source[start..index];
            }
        }

        return source[start..];
    }

    [Fact]
    public void QuittingDuringCaptureAsksFirst()
    {
        var body = MethodBody("private void ExitApplication()");

        Assert.Contains("_serviceActive", body, StringComparison.Ordinal);
        Assert.Contains("ConfirmQuitWhileCapturing", body, StringComparison.Ordinal);
        Assert.Contains("return;", body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheQuestionSaysWhatWillBeLostAndDefaultsToNo()
    {
        var body = MethodBody("private bool ConfirmQuitWhileCapturing()");

        Assert.Contains("失去笔", body, StringComparison.Ordinal);
        // a warning dialog that defaults to "yes" is not a warning
        Assert.Contains("MessageBoxResult.No", body, StringComparison.Ordinal);
    }

    [Fact]
    public void QuittingWhenNothingIsRunningDoesNotNag()
    {
        var body = MethodBody("private void ExitApplication()");

        // the prompt is behind the capturing flag, not unconditional
        var promptAt = body.IndexOf("ConfirmQuitWhileCapturing", StringComparison.Ordinal);
        var flagAt = body.IndexOf("_serviceActive &&", StringComparison.Ordinal);
        Assert.True(flagAt > 0 && flagAt < promptAt, "the confirmation is not gated on capture running");
    }
}
