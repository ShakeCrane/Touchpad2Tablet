using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The app accepts a few command-line switches. They are the only real support tool that works without a UI, so a
/// switch nobody documented may as well not exist - and a switch documented but removed sends the player chasing a
/// flag that does nothing.
/// </summary>
public class CommandLineFlagTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static List<string> ParsedFlags()
    {
        var files = Directory.GetFiles(Path.Combine(Root(), "src", "Touchpad2Tablet.App"), "*.cs");
        var flags = new List<string>();

        foreach (var file in files)
        {
            foreach (Match match in Regex.Matches(File.ReadAllText(file), "\"(--[a-z-]+)\""))
                flags.Add(match.Groups[1].Value);
        }

        return flags.Distinct().ToList();
    }

    [Fact]
    public void EveryFlagIsDocumentedSomewhere()
    {
        var docs = string.Join("\n", new[]
        {
            File.ReadAllText(Path.Combine(Root(), "README.md")),
            File.ReadAllText(Path.Combine(Root(), "docs", "GUIDE.md")),
            File.ReadAllText(Path.Combine(Root(), "docs", "QUICK-VERIFY.md")),
            File.ReadAllText(Path.Combine(Root(), "docs", "PROJECT-STATUS.md"))
        });

        var undocumented = ParsedFlags().Where(flag => !docs.Contains(flag, StringComparison.Ordinal)).ToList();

        Assert.True(undocumented.Count == 0,
            "these command-line switches exist but no document mentions them: " + string.Join(", ", undocumented));
    }

    [Fact]
    public void TheDocsDoNotInventFlags()
    {
        var parsed = ParsedFlags();

        var docs = File.ReadAllText(Path.Combine(Root(), "docs", "QUICK-VERIFY.md"))
                   + File.ReadAllText(Path.Combine(Root(), "README.md"))
                   + File.ReadAllText(Path.Combine(Root(), "docs", "GUIDE.md"));

        // only the app's own switches; probe switches (tools\...) belong to other executables
        var appFlagsInDocs = Regex.Matches(docs, "(?<![\\w-])--(minimized|trace-reports|safe|probe)(?![\\w-])")
            .Select(match => "--" + match.Groups[1].Value)
            .Distinct()
            .ToList();

        var invented = appFlagsInDocs.Where(flag => !parsed.Contains(flag)).ToList();

        Assert.True(invented.Count == 0,
            "these switches are documented but the app does not parse them: " + string.Join(", ", invented));
    }
}
