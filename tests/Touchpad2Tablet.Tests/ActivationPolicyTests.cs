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

    [Fact]
    public void PollingForegroundAgainstDefaultListDoesNotAllocate()
    {
        var rules = new List<string>(RecommendedSettings.Whitelist);
        int Poll()
        {
            int hits = 0;
            for (int i = 0; i < 10000; i++)
                if (ActivationPolicy.ShouldActivate(ActivationPolicy.Whitelist, i % 2 == 0 ? "inari" : "editor",
                    null, false, rules, Empty)) hits++;
            return hits;
        }
        Assert.Equal(5000, Poll());
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = Poll();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(5000, result);
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void NonIndexedRulesRetainWhitespaceAndExactPathSemantics()
    {
        var rules = new HashSet<string> { "  ESTELLA.Exe  ", " D:/Games/game.exe ", " .exe " };
        Assert.True(ActivationPolicy.Matches("estella", null, rules));
        Assert.True(ActivationPolicy.Matches("game", @"D:\games\Game.exe", rules));
        Assert.False(ActivationPolicy.Matches("game", "D:/Elsewhere/game.exe", rules));
        Assert.False(ActivationPolicy.Matches("", null, rules));
    }

    [Fact]
    public void ProtectedGameWithoutAPathStaysMatchable()
    {
        var rules = new List<string>();
        Assert.Equal((1, 0, 0), ActivationPolicy.AddEntries(rules, ["ProtectedGame.exe"]));
        Assert.Equal("ProtectedGame.exe", Assert.Single(rules));
        Assert.True(ActivationPolicy.Matches("ProtectedGame", null, rules));
    }

    [Fact]
    public void BatchCountsDuplicatesAcrossBothPathFormatsAndNames()
    {
        var rules = new List<string> { "Game", "D:/A/game.exe" };
        var counts = ActivationPolicy.AddEntries(rules,
            ["GAME.exe", @"D:\a\GAME.exe", "D:/B/game.exe", "D:/B/./game.exe", "other.exe"]);
        Assert.Equal((2, 3, 0), counts);
        Assert.Equal(4, rules.Count);
        Assert.Equal("other.exe", rules[^1]);
    }

    [Fact]
    public void BulkAdditionRespectsTheSameLimitAsProfileReload()
    {
        var rules = new List<string>();
        var limit = ActivationPolicy.MaxRuleEntries;
        var counts = ActivationPolicy.AddEntries(rules, Enumerable.Range(0, limit + 2).Select(i => $"game{i}.exe"));
        Assert.Equal((limit, 0, 2), counts);
        Assert.Equal(limit, rules.Count);
    }
}
