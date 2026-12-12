using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The status document separates what has been measured from what has not. That separation is the point of the
/// document: a reader who cannot tell the difference will quote an unverified claim as a fact.
/// </summary>
public class StatusDocumentHonestyTests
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
    public void TheReadmeExplainsHowToReadTheSections()
    {
        var text = Status();

        // measured / unverified / known limit / numbers-that-only-hold-here
        Assert.Contains("实测通过", text, StringComparison.Ordinal);
        Assert.Contains("未验证", text, StringComparison.Ordinal);
        Assert.Contains("已知边界", text, StringComparison.Ordinal);
        Assert.Contains("5.1", text, StringComparison.Ordinal);
    }

    [Fact]
    public void UnmeasuredNumbersAreNotClaimedAsMeasured()
    {
        var timings = File.ReadAllText(Path.Combine(
            new DirectoryInfo(AppContext.BaseDirectory).FullName, "..", "..", "..", "..", "..",
            "docs", "TIMINGS.md"));

        // the one number nobody can produce without a human finger has to say so
        Assert.Contains("还缺一项", timings, StringComparison.Ordinal);
        Assert.Contains("用手指", timings, StringComparison.Ordinal);
    }
}
