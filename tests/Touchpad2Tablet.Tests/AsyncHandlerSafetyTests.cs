using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An <c>async void</c> handler has no caller to observe a fault, so an exception there takes the process down
/// mid-operation. Every one of them must therefore catch everything, say something visible, and put the button
/// state back. This pins that shape so a new handler cannot quietly skip it.
/// </summary>
public class AsyncHandlerSafetyTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static IEnumerable<(string Name, string Body)> AsyncVoidHandlers()
    {
        var path = Path.Combine(RepositoryRoot(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs");
        var lines = File.ReadAllLines(path);

        for (var i = 0; i < lines.Length; i++)
        {
            var match = Regex.Match(lines[i], @"private\s+async\s+void\s+(\w+)\s*\(");
            if (!match.Success)
                continue;

            var depth = 0;
            var started = false;
            var body = new List<string>();

            for (var offset = i; offset < Math.Min(i + 200, lines.Length); offset++)
            {
                body.Add(lines[offset]);
                depth += lines[offset].Count(c => c == '{') - lines[offset].Count(c => c == '}');
                if (lines[offset].Contains('{'))
                    started = true;
                if (started && depth <= 0)
                    break;
            }

            yield return (match.Groups[1].Value, string.Join('\n', body));
        }
    }

    [Fact]
    public void EveryAsyncVoidHandlerReportsFailuresVisibly()
    {
        var handlers = AsyncVoidHandlers().ToList();
        Assert.NotEmpty(handlers);

        var offenders = new List<string>();
        foreach (var (name, body) in handlers)
        {
            // the project's convention for the outer guard of an async void handler
            var catchesEverything = body.Contains("async void means there is no caller", StringComparison.Ordinal);
            var saysSomething = body.Contains("Text =", StringComparison.Ordinal)
                                || body.Contains("MessageBox", StringComparison.Ordinal);
            var restoresButton = body.Contains("IsEnabled =", StringComparison.Ordinal);

            if (!catchesEverything || !saysSomething || !restoresButton)
                offenders.Add($"{name} (catch-all={catchesEverything}, message={saysSomething}, restores={restoresButton})");
        }

        Assert.True(offenders.Count == 0,
            "async void handlers need the outer catch-all (marked with its comment), a visible message, and a button restore: "
            + string.Join(" | ", offenders));
    }
}
