using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Every field the report emits from the runtime block has to be explained in the field reference. Two kinds exist:
/// the ones a verdict reads, and the measurements that only explain numbers. Both must be written down, otherwise
/// nobody can tell a deliberate measurement from a field someone forgot to wire up.
/// </summary>
public class RuntimeFieldDocumentationTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static IReadOnlyList<string> EmittedRuntimeFields()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        var start = source.IndexOf("runtime = runtime is null ? null : new", StringComparison.Ordinal);
        Assert.True(start > 0, "the runtime block was not found in ReportServices.cs");
        var block = source.Substring(start, Math.Min(4000, source.Length - start));

        return Regex.Matches(block, "\n\\s+([a-zA-Z]+) = runtime\\.")
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .ToList();
    }

    [Fact]
    public void EveryRuntimeFieldIsExplained()
    {
        var documented = File.ReadAllText(Path.Combine(RepositoryRoot(), "docs", "PROJECT-STATUS.md"));
        var fields = EmittedRuntimeFields();

        Assert.NotEmpty(fields);

        var missing = fields
            .Where(field => !documented.Contains($"`runtime.{field}`", StringComparison.Ordinal))
            .ToList();

        Assert.True(missing.Count == 0,
            "these runtime fields are not explained in PROJECT-STATUS.md: " + string.Join(", ", missing));
    }
}
