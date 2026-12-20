using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The README told readers the project was on v1.8.8 while it shipped v1.8.32 - the kind of drift nobody notices
/// because nothing checks it. These tests keep the two in step.
/// </summary>
public class DocumentationVersionTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string ProjectVersion()
    {
        var csproj = Path.Combine(RepositoryRoot(), "src", "Touchpad2Tablet.App", "Touchpad2Tablet.App.csproj");
        var text = File.ReadAllText(csproj);
        var match = Regex.Match(text, @"<Version>([^<]+)</Version>");
        Assert.True(match.Success, "no <Version> in the app project");
        return match.Groups[1].Value;
    }

    [Fact]
    public void ReadmeVersionMatchesTheProject()
    {
        var expected = "**v" + ProjectVersion() + "**";
        foreach (var name in new[] { "README.md", "README.en.md", "README.ja.md", "README.ko.md" })
        {
            var readme = File.ReadAllText(Path.Combine(RepositoryRoot(), name));
            Assert.Contains(expected, readme);
        }
    }
}
