using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A silent catch is sometimes right (disposing a half-dead handle) and sometimes a way to lose information
/// (a settings save that quietly fails). The two cannot be told apart by the compiler, so every empty catch has to
/// either sit on a cleanup call or explain itself in a comment.
/// </summary>
public class SilentCatchTests
{
    private static readonly string[] CleanupCalls =
    {
        "Dispose", "Release", "ReleaseMutex", "Kill", "Delete", "Set(", "Reset", "Join", "Log", "Write", "Flush",
        "Stop", "Close"
    };

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void EveryEmptyCatchIsCleanupOrExplained()
    {
        var sourceRoot = Path.Combine(RepositoryRoot(), "src");
        var offenders = new List<string>();

        foreach (var path in Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            var lines = File.ReadAllLines(path);

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];

                // only genuinely empty handlers matter; ones that rethrow or log are fine
                var isEmptyCatch = Regex.IsMatch(line, @"catch\s*(\([^)]*\))?\s*\{\s*\}\s*$");
                var isBlockStart = Regex.IsMatch(line, @"catch\s*(\([^)]*\))?\s*$") && i + 1 < lines.Length
                    && lines[i + 1].Trim() == "}";

                if (!isEmptyCatch && !isBlockStart)
                    continue;

                if (CleanupCalls.Any(call => line.Contains(call, StringComparison.Ordinal)))
                    continue;

                var explained = Enumerable.Range(Math.Max(0, i - 2), Math.Min(2, i))
                    .Any(previous => lines[previous].TrimStart().StartsWith("//", StringComparison.Ordinal));

                if (!explained)
                    offenders.Add($"{Path.GetFileName(path)}:{i + 1}: {line.Trim()}");
            }
        }

        Assert.True(offenders.Count == 0,
            "these empty catches neither wrap a cleanup call nor explain why they are silent: "
            + string.Join(" | ", offenders));
    }
}
