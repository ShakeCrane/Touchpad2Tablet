using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A release used to copy the LGPL text out of a git submodule, so a checkout without the submodule could not produce
/// a release - and the licence obligation is not something to leave to a setup step.
/// </summary>
public class LicenceShippingTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    [Fact]
    public void TheLgplTextIsInTheRepositoryItself()
    {
        var file = Path.Combine(Root(), "third_party", "OTD-TouchPad-Support-LGPL-3.0.txt");

        Assert.True(File.Exists(file), "the LGPL text should not depend on the submodule");
        Assert.Contains("GNU LESSER GENERAL PUBLIC LICENSE", File.ReadAllText(file), StringComparison.Ordinal);
    }

    [Fact]
    public void NoWorkflowCopiesItOutOfTheSubmodule()
    {
        var workflows = Path.Combine(Root(), ".github", "workflows");

        foreach (var file in Directory.GetFiles(workflows, "*.yml"))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("OTD-TouchPad-Support/upstream/LICENSE", text);
            Assert.DoesNotContain("OTD-TouchPad-Support\\upstream\\LICENSE", text);
        }
    }

    [Fact]
    public void TheInstallerScriptStagesBeforeItNeedsIscc()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "build-installer.ps1"));

        // a maintainer without Inno Setup installed should still get the staged folder to inspect
        var staging = script.IndexOf("staging into", StringComparison.Ordinal);
        var isccCheck = script.IndexOf("ISCC.exe was not found", StringComparison.Ordinal);

        Assert.True(staging > 0 && isccCheck > staging, "the stage is built before ISCC is required");
    }
}
