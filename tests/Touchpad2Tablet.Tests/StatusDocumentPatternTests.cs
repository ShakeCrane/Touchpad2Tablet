using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Four separate bugs in this project had the same shape: one decision written twice. The status document now
/// records the pattern and the checklist for changing code, and the guards that hold it are named there.
/// </summary>
public class StatusDocumentPatternTests
{
    private static string Status()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "docs", "PROJECT-STATUS.md"));
    }

    [Fact]
    public void ThePatternIsWrittenDown()
    {
        var text = Status();

        Assert.Contains("5.2", text, StringComparison.Ordinal);
        Assert.Contains("同一个决定被写了两遍", text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheChecklistNamesTheGuardsThatExist()
    {
        var text = Status();

        foreach (var guard in new[]
                 {
                     "CrossSurfaceConsistencyTests",
                     "ReportWindowAgreementTests",
                     "RecommendedSettingsTests",
                     "VerdictActionCoverageTests"
                 })
        {
            Assert.Contains(guard, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheNamedGuardFilesAreInTheRepository()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        var testDirectory = Path.Combine(directory!.FullName, "tests", "Touchpad2Tablet.Tests");

        foreach (var guard in new[]
                 {
                     "CrossSurfaceConsistencyTests",
                     "ReportWindowAgreementTests",
                     "RecommendedSettingsTests",
                     "VerdictActionCoverageTests"
                 })
        {
            Assert.True(File.Exists(Path.Combine(testDirectory, guard + ".cs")),
                "the checklist names a guard that does not exist: " + guard);
        }
    }
}
