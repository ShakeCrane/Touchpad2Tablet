using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// When the touchpad is unplugged the program keeps looking for it every two seconds. That enumeration opens the
/// registry and every HID device; doing it on the UI thread meant hours of that work on a machine whose pad stayed
/// away, which is the worst machine to make slower.
/// </summary>
public class RecoveryProbeThreadingTests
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
    public void TheProbeRunsOnTheThreadPool()
    {
        var source = Window();
        var start = source.IndexOf("private void RecoverRemovedDeviceIfAny()", StringComparison.Ordinal);
        Assert.True(start > 0);

        var body = source[start..source.IndexOf("private void EvaluateActivationState()", start, StringComparison.Ordinal)];

        Assert.Contains("Task.Run(", body, StringComparison.Ordinal);
        Assert.Contains("TouchpadNative.Enumerate()", body, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWindowIsTouchedBackOnTheUiThread()
    {
        var source = Window();
        var start = source.IndexOf("private void RecoverRemovedDeviceIfAny()", StringComparison.Ordinal);
        var body = source[start..source.IndexOf("private void EvaluateActivationState()", start, StringComparison.Ordinal)];

        // RefreshDevices touches the window, so it must be posted, not called from the pool thread
        Assert.Contains("Dispatcher.BeginInvoke(", body, StringComparison.Ordinal);
        Assert.Contains("RefreshDevices();", body, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyOneProbeRunsAtATime()
    {
        var source = Window();

        Assert.Contains("Interlocked.CompareExchange(ref _deviceRecoveryProbeRunning, 1, 0)", source,
            StringComparison.Ordinal);
        Assert.Contains("Volatile.Write(ref _deviceRecoveryProbeRunning, 0)", source, StringComparison.Ordinal);
    }
}
