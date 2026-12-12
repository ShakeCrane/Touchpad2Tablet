using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A release build strips Debug.WriteLine, so a warning written there does not exist for the player who needs it.
/// The mouse gate's "the hook did not stop" message was written exactly that way.
/// </summary>
public class NoDebugOnlyWarningsTests
{
    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void NoWarningIsWrittenOnlyToTheDebugStream()
    {
        var sourceRoot = Path.Combine(RepositoryRoot(), "src");
        var offenders = Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("Debug.WriteLine", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "these files write warnings only to the debug stream, where a release build drops them: "
            + string.Join(", ", offenders));
    }
}
