using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The live hint asked "is the driver installed?" several times every two seconds, and each answer read an
/// environment variable and probed two paths on the UI thread. The answer is cached now, and an install drops it.
/// </summary>
public class ClientPathCacheTests
{
    private static string Backend()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "VirtualTabletBackend.cs"));
    }

    [Fact]
    public void ThePathIsResolvedOnce()
    {
        var source = Backend();
        var start = source.IndexOf("public static string? ClientPath", StringComparison.Ordinal);
        var getter = source[start..source.IndexOf("public static bool TryCheckDriver", start, StringComparison.Ordinal)];

        Assert.Contains("if (_clientPathResolved)", getter, StringComparison.Ordinal);
        Assert.Contains("_clientPathResolved = true;", getter, StringComparison.Ordinal);
    }

    [Fact]
    public void AnInstallDropsTheCachedAnswer()
    {
        var source = Backend();

        Assert.Contains("public static void ForgetClientPath()", source, StringComparison.Ordinal);
        Assert.Contains("_clientPathResolved = false;", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWindowForgetsItAfterInstalling()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        var window = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.App",
            "MainWindow.xaml.cs"));

        // the install changes the filesystem, so the next question has to look again
        Assert.Contains("VirtualTabletBackend.ForgetClientPath();", window, StringComparison.Ordinal);
    }
}
