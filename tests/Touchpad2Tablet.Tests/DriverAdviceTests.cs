using System;
using System.IO;
using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Three surfaces tell the player to install the driver. They used to word it three different ways, which reads like
/// three different instructions for one button. The wording now lives in one place.
/// </summary>
public class DriverAdviceTests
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
    public void TheInstructionNamesTheButtonAndThePermission()
    {
        Assert.Contains("安装驱动", DriverAdvice.Install, StringComparison.Ordinal);
        Assert.Contains("管理员", DriverAdvice.Install, StringComparison.Ordinal);
    }

    [Fact]
    public void NoSecondCopyOfTheSentenceExistsInTheCode()
    {
        var source = AllSource();

        // the sentence may appear once, in DriverAdvice itself
        var occurrences = source.Split("需要一次管理员授权").Length - 1;

        Assert.True(occurrences <= 1,
            $"the permission sentence is written {occurrences} times; it should live only in DriverAdvice");
    }

    [Fact]
    public void AllThreeSurfacesReadTheSharedText()
    {
        var firstStep = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "FirstStep.cs"));
        var analyzer = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "DiagnosticAnalyzer.cs"));
        // the checklist text moved into Core, so the third surface is the composer rather than the window
        var checklist = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Diagnostics",
            "ChecklistComposer.cs"));

        Assert.Contains("DriverAdvice.Install", firstStep, StringComparison.Ordinal);
        Assert.Contains("DriverAdvice.Install", analyzer, StringComparison.Ordinal);
        Assert.Contains("DriverAdvice.Install", checklist, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAlternativeBackendIsNotDescribedAsDriverFree()
    {
        // VMulti installs a driver package too; promising otherwise sends the player down a dead end
        Assert.Contains("同样要装一次驱动", DriverAdvice.Alternative, StringComparison.Ordinal);
    }
}
