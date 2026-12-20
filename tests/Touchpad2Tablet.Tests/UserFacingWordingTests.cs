using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A message that names a page or a button the UI does not have is worse than no message: the player hunts for it.
/// This checks the names that appear in guidance text against the ones the XAML actually defines.
/// </summary>
public class UserFacingWordingTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Source(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { RepositoryRoot() }.Concat(parts).ToArray()));

    [Fact]
    public void NoMessagePointsAtTheNonexistentOutputPage()
    {
        var source = Source("src", "Touchpad2Tablet.App", "MainWindow.xaml.cs");

        // the tabs are 开始 / 手感 / 高级设置 / 诊断; "输出" is not one of them
        Assert.DoesNotContain("「输出 →", source);
        Assert.DoesNotContain("「输出」页", source);
    }

    [Fact]
    public void EveryPageNamedInGuidanceIsARealTab()
    {
        // the tabs come from the XAML; a message may only send the player to one of them
        var xaml = Source("src", "Touchpad2Tablet.App", "MainWindow.xaml");
        var code = Source("src", "Touchpad2Tablet.App", "MainWindow.xaml.cs");

        var tabs = Regex.Matches(xaml, "<TabItem[^>]*Header=\"[{]loc:Tr '([^']+)'[}]\"")
            .Select(match => match.Groups[1].Value.Trim())
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(tabs);

        var namedPages = Regex.Matches(code, "「([^」]{1,10})」(?:页| →)")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();

        var wrong = namedPages.Where(page => !tabs.Contains(page)).ToList();

        Assert.True(wrong.Count == 0,
            "these pages are named in guidance text but no tab has that name (tabs: " + string.Join('/', tabs)
            + "): " + string.Join(" / ", wrong));
    }

    [Fact]
    public void OneModeOneName()
    {
        var source = Source("src", "Touchpad2Tablet.App", "MainWindow.xaml.cs");

        // ActivationModeLabel calls it 总是开启; a second name sends the player looking for another mode
        Assert.DoesNotContain("「始终运行」", source);
    }
}
