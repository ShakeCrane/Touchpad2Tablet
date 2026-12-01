using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The activation rules decide whether a pen is mounted at all, so they are pinned here: the window
/// only reports what it saw and this policy owns every decision.
/// </summary>
public class ActivationPolicyTests
{
    private static readonly string[] Empty = Array.Empty<string>();

    [Fact]
    public void AlwaysOffNeverActivates()
    {
        Assert.False(ActivationPolicy.ShouldActivate(
            ActivationPolicy.AlwaysOff, "osu!", @"C:\games\osu!\osu!.exe", false,
            new[] { "osu!.exe" }, Empty));
    }

    [Fact]
    public void AlwaysOnActivatesForAnyKnownForeground()
    {
        Assert.True(ActivationPolicy.ShouldActivate(
            ActivationPolicy.AlwaysOn, "notepad", @"C:\Windows\notepad.exe", false, Empty, Empty));
    }

    [Fact]
    public void AlwaysOnStaysActiveWhileOurOwnWindowIsInFront()
    {
        // The window has to keep capturing to feed its own live preview.
        Assert.True(ActivationPolicy.ShouldActivate(
            ActivationPolicy.AlwaysOn, null, null, isOwnProcess: true, Empty, Empty));
    }

    [Fact]
    public void AlwaysOnDoesNotStayActiveForAnUnknownForeground()
    {
        // A locked desktop or a protected process reports no name; a pen must not stay mounted there.
        Assert.False(ActivationPolicy.ShouldActivate(
            ActivationPolicy.AlwaysOn, null, null, isOwnProcess: false, Empty, Empty));
    }

    [Theory]
    [InlineData("whitelist")]
    [InlineData("WHITELIST")]
    [InlineData("Whitelist")]
    public void ModeIsComparedWithoutCaseSensitivity(string stored)
    {
        Assert.True(ActivationPolicy.ShouldActivate(
            stored, "osu!", @"C:\games\osu!\osu!.exe", false, new[] { "osu!.exe" }, Empty));
    }

    [Fact]
    public void UnknownModeFallsBackToTheSafeDefault()
    {
        Assert.Equal(ActivationPolicy.Whitelist, ActivationPolicy.Normalize("somethingElse"));
        Assert.False(ActivationPolicy.ShouldActivate(
            "somethingElse", "osu!", @"C:\games\osu!\osu!.exe", false, Empty, Empty));
    }

    [Fact]
    public void WhitelistMatchesABareExecutableName()
    {
        Assert.True(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Whitelist, "osu!", null, false, new[] { "osu!.exe" }, Empty));
    }

    [Fact]
    public void WhitelistMatchesAFullPathExactly()
    {
        Assert.True(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Whitelist, "osu!", @"C:\games\osu!\osu!.exe", false,
            new[] { @"C:\games\osu!\osu!.exe" }, Empty));
    }

    [Fact]
    public void APathRuleNeverDegradesToMatchingTheSameFileNameElsewhere()
    {
        // This is the rule that stops an unrelated copy of osu!.exe from unlocking the pen.
        Assert.False(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Whitelist, "osu!", @"D:\other\osu!\osu!.exe", false,
            new[] { @"C:\games\osu!\osu!.exe" }, Empty));
    }

    [Fact]
    public void BlacklistDeactivatesOnlyForItsOwnMatches()
    {
        Assert.False(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Blacklist, "osu!", @"C:\games\osu!\osu!.exe", false,
            Empty, new[] { "osu!.exe" }));

        Assert.True(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Blacklist, "notepad", @"C:\Windows\notepad.exe", false,
            Empty, new[] { "osu!.exe" }));
    }

    [Fact]
    public void WhitelistWithoutAForegroundApplicationIsInactive()
    {
        Assert.False(ActivationPolicy.ShouldActivate(
            ActivationPolicy.Whitelist, null, null, false, new[] { "osu!.exe" }, Empty));
    }

    [Theory]
    [InlineData("osu!.exe", false)]
    [InlineData(@"C:\games\osu!\osu!.exe", true)]
    [InlineData(@"C:/games/osu!/osu!.exe", true)]
    [InlineData("", false)]
    public void PathLikeDetection(string entry, bool expected)
    {
        Assert.Equal(expected, ActivationPolicy.LooksLikePath(entry));
    }

    [Fact]
    public void KnownModesAreRecognisedRegardlessOfCase()
    {
        Assert.True(ActivationPolicy.IsKnown("alwayson"));
        Assert.True(ActivationPolicy.IsKnown("AlwaysOff"));
        Assert.False(ActivationPolicy.IsKnown("nonsense"));
        Assert.False(ActivationPolicy.IsKnown(null));
    }
}
