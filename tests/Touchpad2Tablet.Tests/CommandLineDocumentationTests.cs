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

    [Fact]
    public void EveryFlagIsDocumentedInBothReadmes()
    {
        var flags = FlagsTheProgramAccepts();
        Assert.NotEmpty(flags);

        var chinese = File.ReadAllText(Path.Combine(Root(), "README.md"));
        var english = File.ReadAllText(Path.Combine(Root(), "README.en.md"));

        foreach (var flag in flags)
        {
            Assert.Contains(flag, chinese, StringComparison.Ordinal);
            Assert.Contains(flag, english, StringComparison.Ordinal);
        }
    }
}
