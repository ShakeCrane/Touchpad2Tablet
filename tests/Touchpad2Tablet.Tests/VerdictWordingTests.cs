using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The verdict messages are read by players, not by the person who wrote them. "HID 集合", "Win32 错误" and friends
/// name the machinery instead of the situation, so they have no place in a sentence the first screen shows.
/// </summary>
public class VerdictWordingTests
{
    private static string Analyzer()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.Core",
            "Diagnostics", "DiagnosticAnalyzer.cs"));
    }

    [Fact]
    public void MessagesDoNotNameTheMachinery()
    {
        var source = Analyzer();

        // only the string literals matter; the surrounding C# may of course mention HID
        var literals = source.Split('\n')
            .Where(line => line.Contains("new(Info", StringComparison.Ordinal)
                           || line.Contains("new(Medium", StringComparison.Ordinal)
                           || line.Contains("new(High", StringComparison.Ordinal)
                           || line.TrimStart().StartsWith("\"", StringComparison.Ordinal)
                           || line.Contains("? $\"", StringComparison.Ordinal))
            .ToList();

        var banned = new[] { "HID", "Win32", "IOCTL", "URB", "Raw Input", "usbip", "UDP" };
        var offenders = literals
            .Where(line => banned.Any(term => line.Contains(term, StringComparison.Ordinal)))
            .Select(line => line.Trim())
            .Where(line => !line.StartsWith("///", StringComparison.Ordinal))
            .ToList();

        Assert.True(offenders.Count == 0,
            "these verdict strings name the machinery instead of the situation: " + string.Join(" | ", offenders));
    }

    [Fact]
    public void ErrorsAreReportedAsNumbersAUserCanQuote()
    {
        var source = Analyzer();

        // "系统错误码 1409" is something a player can paste into a search box
        Assert.Contains("系统错误码", source, StringComparison.Ordinal);
    }
}
