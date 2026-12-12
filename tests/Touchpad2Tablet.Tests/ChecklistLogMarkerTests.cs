using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The checklist tells people to look for log markers such as "capture start:". If a marker is renamed in the code
/// and not in the docs, the instruction silently stops matching anything.
/// </summary>
public class ChecklistLogMarkerTests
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
    public void EveryLogMarkerTheChecklistQuotesIsWrittenByTheApp()
    {
        var app = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
        var checklist = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "QUICK-VERIFY.md"));

        // Markers appear two ways: quoted inline (`capture start:`) and as literal lines inside a code fence
        // (capture stop: ...). Both must be real prefixes the app writes.
        var inline = Regex.Matches(checklist, "`([a-z][a-z ]{3,20}): ")
            .Select(match => match.Groups[1].Value);
        var fenced = Regex.Matches(checklist, "(?m)^([a-z][a-z ]{3,20}): ")
            .Select(match => match.Groups[1].Value);

        var quoted = inline.Concat(fenced).Distinct().ToList();

        Assert.NotEmpty(quoted);

        var missing = quoted
            .Where(marker => !app.Contains(marker + ":", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            "the checklist quotes log markers the app never writes: " + string.Join(", ", missing));
    }
}
