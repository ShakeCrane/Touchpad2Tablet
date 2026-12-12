using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The display list is cached because enumerating it is a Win32 call. One of the readers runs every two seconds
/// (the live hint), so a direct enumeration there is a call nobody asked for.
/// </summary>
public class MonitorCacheTests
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
    public void MonitorCountComesFromTheCache()
    {
        var source = Window();

        // the only direct enumeration allowed is inside MonitorLists() itself
        var direct = source.Split("MonitorTargets.Enumerate()").Length - 1;
        Assert.True(direct <= 1, $"the display list is enumerated directly {direct} times");
    }

    [Fact]
    public void TheCacheExistsAndReportsTheCount()
    {
        var source = Window();

        Assert.Contains("MonitorLists()", source, StringComparison.Ordinal);
        Assert.Contains("MonitorCount = MonitorLists().Count", source, StringComparison.Ordinal);
    }
}
