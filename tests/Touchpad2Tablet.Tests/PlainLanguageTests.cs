using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A copy review listed the words a maintainer uses that a player should never have to learn. "Backend" was the worst:
/// it labelled a header field, a page section, a picker and half the diagnostic sentences.
/// </summary>
public class PlainLanguageTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string[] PlayerFacing()
    {
        var files = Directory.GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(Root(), "src"), "*.xaml", SearchOption.AllDirectories));

        return files.ToArray();
    }

    [Theory]
    [InlineData("本软件")]
    [InlineData("本程序")]

    [InlineData("后端")]
    [InlineData("挂载")]
    [InlineData("失活")]
    [InlineData("链路")]
    public void NoPlayerFacingStringUsesTheWord(string jargon)
    {
        var offenders = PlayerFacing()
            .SelectMany(path => File.ReadAllLines(path).Select((line, index) => (path, line, index)))
            .Where(entry => entry.line.Contains(jargon, StringComparison.Ordinal)
                            // a quoted string that is Chinese text; identifiers such as `backend` are not copy
                            && System.Text.RegularExpressions.Regex.IsMatch(entry.line, "[\u4e00-\u9fff]"))
            .Select(entry => $"{Path.GetFileName(entry.path)}:{entry.index + 1}")
            .ToArray();

        // a report field note may name the JSON field it explains, so one survivor is allowed
        Assert.True(offenders.Length <= 1, $"{jargon} still appears in: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void TheOutputChoiceIsCalledAnOutput()
    {
        var xaml = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml"));

        Assert.Contains("输出方式", xaml, StringComparison.Ordinal);
    }
}
