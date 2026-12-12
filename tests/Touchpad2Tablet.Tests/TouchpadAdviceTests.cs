using System;
using System.IO;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Three surfaces say "no usable touchpad" and used to give three different next steps. One sentence now, in one
/// place - and it must not name an internal usage page, which means nothing to a player.
/// </summary>
public class TouchpadAdviceTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string AllSource() =>
        string.Join("\n", Directory
            .GetFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText));

    [Fact]
    public void TheAdviceSaysWhatToCheckFirst()
    {
        Assert.Contains("精密触摸板", TouchpadAdvice.Check, StringComparison.Ordinal);
        Assert.Contains("设备管理器", TouchpadAdvice.Check, StringComparison.Ordinal);
        Assert.Contains("独占", TouchpadAdvice.Exclusive, StringComparison.Ordinal);
    }

    [Fact]
    public void NobodyNamesTheUsagePageToAPlayer()
    {
        // 0x0D/0x05 is how the code thinks; the verdict used to print it
        Assert.DoesNotContain("0x0D/0x05", AllSource());
    }

    [Fact]
    public void AllThreeSurfacesReadTheSharedText()
    {
        var firstStep = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "FirstStep.cs"));
        var analyzer = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "DiagnosticAnalyzer.cs"));
        var checklist = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "ChecklistComposer.cs"));

        Assert.Contains("TouchpadAdvice.", firstStep, StringComparison.Ordinal);
        Assert.Contains("TouchpadAdvice.", analyzer, StringComparison.Ordinal);
        Assert.Contains("TouchpadAdvice.", checklist, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSentenceIsNotCopiedAnywhereElse()
    {
        var source = AllSource();
        var copies = source.Split("确认这块板是精密触摸板").Length - 1;

        Assert.True(copies <= 1, $"the sentence appears {copies} times; it should live only in TouchpadAdvice");
    }
}
