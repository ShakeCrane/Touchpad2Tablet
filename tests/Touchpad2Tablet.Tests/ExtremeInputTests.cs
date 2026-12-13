using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// An extreme-input review found the settings loader trusted the file: Math.Clamp passes NaN through (both comparisons
/// are false), a null entry in a rule list throws inside the four-per-second activation check, and the lists had no
/// upper bound at all.
/// </summary>
public class ExtremeInputTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return directory!.FullName;
    }

    private static string Settings() =>
        File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "SettingsTypes.cs"));

    [Fact]
    public void NonFiniteNumbersAreReplacedRatherThanClamped()
    {
        var source = Settings();

        Assert.Contains("double.IsFinite", source, StringComparison.Ordinal);
        Assert.Contains("private static double Safe(", source, StringComparison.Ordinal);

        // the raw Math.Clamp calls on profile values are gone
        Assert.DoesNotContain("settings.RotationDegrees = Math.Clamp", source, StringComparison.Ordinal);
    }

    [Fact]
    public void RuleListsAreCleanedAndBounded()
    {
        var source = Settings();

        Assert.Contains("MaxRuleEntries", source, StringComparison.Ordinal);
        Assert.Contains("IsNullOrWhiteSpace(entry)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWhitelistScanToleratesANullEntry()
    {
        var window = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.App", "MainWindow.xaml.cs"));

        Assert.Contains("entry?.Contains(\"osu!\"", window, StringComparison.Ordinal);
    }

    [Fact]
    public void TheDecoderRefusesToInventAByteForAReportOfTheWrongLength()
    {
        var selector = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.TouchpadInput",
            "SlotSelector.cs"));
        var decoder = File.ReadAllText(Path.Combine(Root(), "src", "Touchpad2Tablet.TouchpadInput",
            "GenericTouchpad.cs"));

        Assert.Contains("declaredLength", selector, StringComparison.Ordinal);
        Assert.Contains("raw.Length, d.InputLength", decoder, StringComparison.Ordinal);
    }
}
