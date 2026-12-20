using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The flag table drifted from the code: <c>--minimized</c> existed but was undocumented, and the English readme had no
/// table at all. A flag that is accepted but not written down is one nobody can use.
/// </summary>
public class CommandLineDocumentationTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string[] FlagsTheProgramAccepts()
    {
        var sources = Directory.GetFiles(Path.Combine(Root(), "src", "Touchpad2Tablet.App"), "*.cs",
            SearchOption.AllDirectories);

        return sources
            .SelectMany(path => File.ReadAllLines(path))
            .SelectMany(line => Regex.Matches(line, "\"(--[a-z-]+)\"").Select(match => match.Groups[1].Value))
            .Distinct()
            .OrderBy(flag => flag, StringComparer.Ordinal)
            .ToArray();
    }

    [Theory]
    [InlineData("README.md", "GUIDE.md", "提交问题")]
    [InlineData("README.en.md", "GUIDE.en.md", "Report issue")]
    [InlineData("README.ja.md", "GUIDE.ja.md", "問題を報告")]
    [InlineData("README.ko.md", "GUIDE.ko.md", "문제 신고")]
    public void PlayersCanFindTheGuideAndReportProblemsWithoutLaunchingTheApp(string home, string guide, string report)
    {
        var text = File.ReadAllText(Path.Combine(Root(), home));
        const string template = "device-compatibility.md";
        Assert.Contains("/docs/" + guide, text);
        Assert.Contains(report, text);
        Assert.True(File.Exists(Path.Combine(Root(), "docs", guide)));
        Assert.Contains("/issues/new?template=" + template, text);
        Assert.True(File.Exists(Path.Combine(Root(), ".github", "ISSUE_TEMPLATE", template)));
    }

    [Fact]
    public void EveryFlagIsDocumentedInBothGuides()
    {
        var flags = FlagsTheProgramAccepts();
        Assert.NotEmpty(flags);

        var chinese = File.ReadAllText(Path.Combine(Root(), "docs", "GUIDE.md"));
        var english = File.ReadAllText(Path.Combine(Root(), "docs", "GUIDE.en.md"));

        foreach (var flag in flags)
        {
            Assert.Contains(flag, chinese, StringComparison.Ordinal);
            Assert.Contains(flag, english, StringComparison.Ordinal);
        }
    }
}
