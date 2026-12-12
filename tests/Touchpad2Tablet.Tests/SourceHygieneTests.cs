using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Source-level guards for bug classes that compile cleanly and only bite at runtime. Each one exists because the
/// pattern already caused a real failure once; a test is cheaper than remembering.
/// </summary>
public class SourceHygieneTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { RepositoryRoot() }.Concat(parts).ToArray()));

    [Fact]
    public void NullableDelegatesAreNeverCalledAsMethods()
    {
        // `Trace(...)` on a nullable static delegate throws NullReferenceException in the product, where no sink is
        // installed. It turned "port already in use" into "object reference not set" once already.
        var source = Read("src", "Touchpad2Tablet.VirtualTablet", "UsbIpServer.cs");

        var badCalls = Regex.Matches(source, @"(?<!\.)\bTrace\s*\(")
            .Count;

        Assert.Equal(0, badCalls);
        Assert.Contains("Trace?.Invoke(", source);
    }

    [Fact]
    public void AsyncVoidHandlersGuardTheirBody()
    {
        // `async void` has no caller to observe a fault; an unhandled exception inside takes the process down.
        var source = Read("src", "Touchpad2Tablet.App", "MainWindow.xaml.cs");

        foreach (Match match in Regex.Matches(source, @"private\s+async\s+void\s+(\w+)\s*\([^)]*\)\s*\{"))
        {
            var name = match.Groups[1].Value;
            var body = source.Substring(match.Index, Math.Min(4000, source.Length - match.Index));

            // the very next statement after the opening brace should start the guard
            var afterBrace = body[(body.IndexOf('{') + 1)..].TrimStart();
            Assert.True(afterBrace.StartsWith("try", StringComparison.Ordinal),
                $"{name} is async void without a try/catch guard");
        }
    }

    /// <summary>
    /// The documents are written in Chinese and English. A Cyrillic word means a typo slipped in and nobody read
    /// the sentence aloud - exactly what happened once with "它不работа".
    /// </summary>
    [Fact]
    public void NoDocumentContainsStrayCyrillic()
    {
        var root = RepositoryRoot();
        var documents = Directory.GetFiles(root, "*.md", SearchOption.TopDirectoryOnly)
            .Concat(Directory.GetFiles(Path.Combine(root, "docs"), "*.md", SearchOption.TopDirectoryOnly));

        var offenders = new List<string>();
        foreach (var path in documents)
        {
            var text = File.ReadAllText(path);
            if (text.Any(ch => ch >= '\u0400' && ch <= '\u04FF'))
                offenders.Add(Path.GetFileName(path));
        }

        Assert.True(offenders.Count == 0,
            "these documents contain Cyrillic characters: " + string.Join(", ", offenders));
    }
}
