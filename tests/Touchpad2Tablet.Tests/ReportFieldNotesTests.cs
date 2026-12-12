using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Touchpad2Tablet.Core.Diagnostics;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A report full of unexplained names costs a round trip every time: "what is gateSuppressed?". The notes travel
/// with the file - and every note has to describe a field that actually exists, or it becomes another
/// promise-pointing-at-nothing.
/// </summary>
public class ReportFieldNotesTests
{
    private static string RepositoryRoot() => Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void ThereAreNotesWorthShipping()
    {
        Assert.True(ReportFieldNotes.Notes.Count >= 8, "too few notes to be useful");
        Assert.All(ReportFieldNotes.Notes, pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value)));
    }

    [Fact]
    public void EveryNoteDescribesAFieldTheReportActuallyCarries()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        var missing = new List<string>();
        foreach (var key in ReportFieldNotes.Notes.Keys)
        {
            // "runtime.gateSuppressed" -> the report writes "gateSuppressed = ..."
            var field = key[(key.IndexOf('.') + 1)..];

            if (!source.Contains(field + " = ", StringComparison.Ordinal)
                && !source.Contains(field + ",", StringComparison.Ordinal))
            {
                missing.Add(key);
            }
        }

        Assert.True(missing.Count == 0,
            "these notes describe fields the report does not have: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheNotesAreInTheReport()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryRoot(),
            "src", "Touchpad2Tablet.App", "ReportServices.cs"));

        Assert.Contains("notes = ReportFieldNotes.Notes", source, StringComparison.Ordinal);
    }
}
