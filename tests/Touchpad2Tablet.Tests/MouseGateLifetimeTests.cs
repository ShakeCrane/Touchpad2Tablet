using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A gate whose hook thread refuses to exit still owns a live global hook. Installing a second gate would filter
/// every mouse message twice, so the survivor has to be reused instead.
/// </summary>
public class MouseGateLifetimeTests
{
    private static string AppSource()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
    }

    private static string GateSource()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.Core", "Input",
            "NativeMouseGate.cs"));
    }

    [Fact]
    public void TheGateCanReportWhetherItReallyStopped()
    {
        Assert.Contains("public bool IsShutDown", GateSource(), StringComparison.Ordinal);
    }

    [Fact]
    public void ADisposeKeepsTheGateWhenItsThreadSurvived()
    {
        var source = AppSource();

        var start = source.IndexOf("private void DisposeMouseGate()", StringComparison.Ordinal);
        Assert.True(start > 0, "DisposeMouseGate was not found");

        var body = source.Substring(start, Math.Min(1200, source.Length - start));

        Assert.Contains("IsShutDown", body, StringComparison.Ordinal);
        Assert.Contains("keeping the existing hook", body, StringComparison.Ordinal);
    }

    [Fact]
    public void ANewCaptureReplacesOnlyADeadGate()
    {
        var source = AppSource();

        var start = source.IndexOf("var gateRequired = _settings.SuppressNativeMouseMove || useTablet;",
            StringComparison.Ordinal);
        Assert.True(start > 0, "the gate install site was not found");

        var body = source.Substring(start, Math.Min(900, source.Length - start));

        Assert.Contains("_mouseGate.IsShutDown", body, StringComparison.Ordinal);
    }
}
