using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The checklist tells users to click buttons by name. A name that does not exist sends them looking for
/// something that is not on screen, so the quoted labels must come from the code.
/// </summary>
public class ChecklistButtonTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void EveryButtonTheChecklistNamesExistsInTheCode()
    {
        var window = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
        var checklist = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "QUICK-VERIFY.md"));

        // labels come from two places: the hint-button switch (which uses a ternary for one of them) and the
        // XAML Content attributes on the diagnostics page
        var xaml = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

        // the action labels now live in Core next to the action ids
        var coreFactory = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.Core", "Diagnostics", "DiagnosticAnalyzer.cs"));
        var combined = window + coreFactory;

        var labels = Regex.Matches(combined, "\"([^\"]{2,12})\"")
            .Select(match => match.Groups[1].Value)
            .Concat(Regex.Matches(xaml, "Content=\"[{]loc:Tr '([^']{2,12})'[}]\"")
                .Select(match => match.Groups[1].Value))
            .ToHashSet();

        // Button names are short, have no spaces and no digits; section titles such as 「4.5 报告字段速查」 do,
        // and were being reported as invented buttons.
        var quoted = Regex.Matches(checklist, "「([^」]{2,12})」")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Where(name => !name.Any(char.IsDigit) && !name.Contains(' '))
            .Where(name => name.Contains("设备") || name.Contains("输入") || name.Contains("驱动")
                        || name.Contains("触点") || name.Contains("数位板") || name.Contains("结论")
                        || name.Contains("报告") || name.Contains("虚拟笔"))
            .ToList();

        Assert.NotEmpty(quoted);

        var invented = quoted.Where(name => !labels.Contains(name)).ToList();
        Assert.True(invented.Count == 0,
            "the checklist names buttons the window does not have: " + string.Join(", ", invented));
    }
}
