using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The checklist tells people how to read the installed version and what a wrong reading means. If the version
/// example drifts from the real one, the instruction stops matching reality.
/// </summary>
public class ChecklistVersionExampleTests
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
    public void TheExampleVersionInTheChecklistMatchesTheProject()
    {
        var project = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "Touchpad2Tablet.App.csproj"));
        var version = Regex.Match(project, "<Version>([0-9.]+)</Version>").Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(version), "the project version was not found");

        var checklist = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "QUICK-VERIFY.md"));

        // the table quotes the installed version as an example; it has to be a real one
        var examples = Regex.Matches(checklist, "`([0-9]+\\.[0-9]+\\.[0-9]+)\\.[0-9]+`")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();

        Assert.NotEmpty(examples);
        Assert.All(examples, example => Assert.Equal(version, example));
    }
}
