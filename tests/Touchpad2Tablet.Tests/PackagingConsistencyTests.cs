using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A review found the installer offered "install for all users" while every piece of state is per-user, and an
/// upgrade test pinned to the version it was written next to - so it failed on every later release and nobody
/// noticed.
/// </summary>
public class PackagingConsistencyTests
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
    public void TheInstallerDoesNotOfferAnAllUsersModeInTheWizard()
    {
        var iss = File.ReadAllText(Path.Combine(Root(), "installer", "touchpad2tablet.iss"));

        // a dialog override would put half the state under the administrator account
        Assert.Contains("PrivilegesRequiredOverridesAllowed=commandline", iss, StringComparison.Ordinal);
        Assert.DoesNotContain("PrivilegesRequiredOverridesAllowed=dialog", iss);
    }

    [Fact]
    public void TheInstallerDoesNotDeleteAWholeToolsDirectory()
    {
        var iss = File.ReadAllText(Path.Combine(Root(), "installer", "touchpad2tablet.iss"));

        // the user can point {app} at an existing folder; a recursive delete there destroys their files
        Assert.DoesNotContain("filesandordirs; Name: \"{app}\\tools\"", iss);
        Assert.Contains("install-virtual-tablet.ps1", iss, StringComparison.Ordinal);
    }

    [Fact]
    public void TheUpgradeTestComparesAgainstTheProjectVersion()
    {
        var script = File.ReadAllText(Path.Combine(Root(), "tools", "upgrade-install-test.ps1"));

        Assert.Contains("$projectVersion", script, StringComparison.Ordinal);
        Assert.DoesNotContain("$newApp -like '1.8.*'", script);
    }

    [Fact]
    public void TheParseCheckExists()
    {
        // the actual parsing needs the PowerShell engine, so it lives in a script; this keeps the two together
        var script = Path.Combine(Root(), "tools", "tools-parse-check.ps1");

        Assert.True(File.Exists(script), "tools-parse-check.ps1 is missing");
        Assert.Contains("Parser]::ParseFile", File.ReadAllText(script), StringComparison.Ordinal);
    }
}
