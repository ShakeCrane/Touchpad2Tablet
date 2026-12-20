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

    [Fact]
    public void LtsReleaseIncludesAllFourLanguages()
    {
        var root = RepositoryRoot();
        var notes = File.ReadAllText(Path.Combine(root, "docs", $"RELEASE-NOTES-v{ProjectVersion()}.md"));
        foreach (var heading in new[] { "简体中文", "English", "日本語", "한국어" })
            Assert.Contains("### " + heading, notes);

        var setup = File.ReadAllLines(Path.Combine(root, "installer", "touchpad2tablet.iss"));
        var messages = setup.SkipWhile(line => line != "[CustomMessages]").Skip(1)
            .TakeWhile(line => !line.StartsWith('[')).Where(line => line.Contains('='))
            .Select(line => line.Split('=', 2)).ToDictionary(parts => parts[0], parts => parts[1]);
        Assert.NotEmpty(messages);
        foreach (var key in messages.Keys.Select(key => key.Split('.', 2)[1]).Distinct())
        {
            string[] Slots(string value) => Regex.Matches(value, @"%\d+").Select(m => m.Value).Order().ToArray();
            foreach (var language in new[] { "chinese", "english", "japanese", "korean" })
            {
                var translation = messages[language + "." + key];
                Assert.False(string.IsNullOrWhiteSpace(translation));
                Assert.Equal(Slots(messages["english." + key]), Slots(translation));
            }
        }
    }
}
