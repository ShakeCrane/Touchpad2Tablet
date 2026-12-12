using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Every verdict the analyser can emit has to be documented with the data that makes it fire. Two of them were
/// silent for months because nothing checked that their counters were ever assigned.
/// </summary>
public class VerdictDocumentationTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static IReadOnlyList<string> EmittedCodes()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.Core", "Diagnostics", "DiagnosticAnalyzer.cs"));

        return Regex.Matches(source, "new\\((?:High|Medium|Info),\\s*\"([a-z0-9\\-]+)\"")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .OrderBy(code => code)
            .ToList();
    }

    [Theory]
    [InlineData("PROJECT-STATUS.md")]   // the table that names the counter behind each verdict
    [InlineData("QUICK-VERIFY.md")]     // the table a player follows when something is wrong
    public void EveryEmittedVerdictIsListedWithItsTrigger(string document)
    {
        var documented = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", document));

        var codes = EmittedCodes();
        Assert.NotEmpty(codes);

        var missing = codes.Where(code => !documented.Contains($"`{code}`", StringComparison.Ordinal)).ToList();

        Assert.True(missing.Count == 0,
            $"these verdicts are not listed in {document}: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheTableAndTheAnalyserAgreeOnTheNumberOfVerdicts()
    {
        var documented = File.ReadAllText(
            Path.Combine(RepositoryRoot(), "docs", "PROJECT-STATUS.md"));

        // every row of the audit table starts with a backticked code
        var rows = documented.Split('\n')
            .Where(line => line.StartsWith("| `", StringComparison.Ordinal))
            .Select(line => line.Split('`')[1])
            .Distinct()
            .ToList();

        var codes = EmittedCodes();
        Assert.Equal(codes.Count, rows.Count(row => codes.Contains(row)));
    }
}
