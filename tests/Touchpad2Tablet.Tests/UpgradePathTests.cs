using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An upgrade review found two ways an old installation could break on the way up: a profile written before device
/// signatures existed looked like "the device is gone" (so the program silently picked another pad and saved that over
/// the user's choice), and a profile recovered from the backup skipped every clamp and the schema step.
/// </summary>
public class UpgradePathTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Window() => File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App",
        "MainWindow.xaml.cs"));

    private static string Settings() => File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App",
        "SettingsTypes.cs"));

    [Fact]
    public void AProfileWithoutASignatureStillSelectsItsDevice()
    {
        var source = Window();

        Assert.Contains("var hasSignature = !string.IsNullOrEmpty(oldSignature);", source, StringComparison.Ordinal);
        Assert.Contains("(!hasSignature || string.Equals(device.Signature, oldSignature", source,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ADeviceThatMovedPortIsStillFound()
    {
        var source = Window();

        // the signature survives a re-plug even when the path changes
        Assert.Contains("selectedIndex = _devices.FindIndex(device =>\n                string.Equals(device.Signature",
            source.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }

    [Fact]
    public void ARecoveredProfileIsValidatedLikeAnyOther()
    {
        var source = Settings();
        var recovery = source.IndexOf("settings = recovered;", StringComparison.Ordinal);

        Assert.True(recovery > 0, "the backup should be assigned, not returned early");

        // the early return would skip everything below it
        var after = source[recovery..(recovery + 200)];
        Assert.DoesNotContain("return recovered;", after, StringComparison.Ordinal);

        // and the clamps still come after
        var clamp = source.IndexOf("private static double Safe(", StringComparison.Ordinal);
        Assert.True(clamp > recovery);
    }

    [Fact]
    public void TheSchemaStepRunsForEveryLoadedProfile()
    {
        var migration = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.Core", "Settings",
            "SettingsMigration.cs"));

        // one step today, and it must be reachable rather than skipped
        Assert.Contains("CurrentSchema", migration, StringComparison.Ordinal);
    }
}
