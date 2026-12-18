using System.Linq;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// A fresh profile and the "应用推荐设置" button describe the same recommendation. They used to hold two copies of the
/// same numbers, which is how the two drift apart without anyone noticing.
/// </summary>
public class RecommendedSettingsTests
{
    [Theory]
    [InlineData("osu!", @"D:\Games\osu!\osu!.exe", true)]
    [InlineData("osu!", @"C:\osulazer\current\osu!.exe", false)]
    [InlineData("osu!", null, true)]
    [InlineData("ESTELLA.exe", null, true)]
    [InlineData("estella", null, true)]
    [InlineData("editor", null, true)]
    public void GameOutput(string name, string? path, bool pen) =>
        Assert.Equal(pen, RecommendedSettings.NeedsVirtualPen(name, path));

    [Theory]
    [InlineData("C:/Users/lazer/Games/osu!/osu!.exe", true)]
    [InlineData("D:/Blazer/osu!/osu!.exe", true)]
    [InlineData("D:/osu! lazer/current/osu!.exe", false)]
    [InlineData("D:/osu! (lazer)/osu!.exe", false)]
    [InlineData("D:/Games/osu!lazer-2026.1117.0/osu!.exe", false)]
    [InlineData("D:/Games/osu!lazer-portable/osu!.exe", false)]
    [InlineData("D:/Games/osu! lazer (portable)/osu!.exe", false)]
    [InlineData("D:/Games/osulazer_2026/osu!.exe", false)]
    [InlineData("D:/Games/Blazer-portable/osu!.exe", true)]
    [InlineData("C:/Users/osulazer-2026/Games/osu!/osu!.exe", true)]
    [InlineData("D:/OSU-LAZER/osu!.exe", false)]
    [InlineData("C:/Users/lazer/AppData/Local/osulazer/current/osu!.exe", false)]
    public void EditionMatchesAcrossSetupRuntimeAndAdvice(string path, bool stable)
    {
        Assert.Equal(stable, RecommendedSettings.EntryNeedsPen(path, null));
        Assert.Equal(stable, RecommendedSettings.NeedsVirtualPen("osu!", path));
        Assert.Equal(stable, Touchpad2Tablet.Core.Diagnostics.FirstStep.IsStable("osu!", path));
        var routes = new Dictionary<string, string> { ["osu-stable"] = "tablet", ["osu-lazer"] = "vmulti" };
        Assert.Equal(!stable, RecommendedSettings.NeedsVirtualPen("osu!", path, routes));
    }

    [Theory]
    [InlineData("D:/Portable/current/osu!.exe", "osu!(lazer)", "osu!.dll", false)]
    [InlineData("D:/lazer/osu!.exe", "osu!", "osu!.exe", true)]
    public void ProductMetadataOverridesFolderHintsButNeverPlayerChoices(
        string path, string product, string original, bool stable)
    {
        var editions = new OsuEditions();
        Assert.NotEqual(stable, RecommendedSettings.EntryNeedsPen(path, null, editions));
        editions.Remember(path.ToUpperInvariant(), OsuEditions.Identify(product, original));
        Assert.Equal(stable, RecommendedSettings.EntryNeedsPen(path, null, editions));
        Assert.Equal(stable, RecommendedSettings.NeedsVirtualPen("osu!", path, null, editions));
        Assert.Equal(stable, Touchpad2Tablet.Core.Diagnostics.FirstStep.IsStable("osu!", path, editions));
        Assert.Equal(new DriverNeeds(stable, !stable), RecommendedSettings.DriversForGames([path], null, editions));
        var routes = new Dictionary<string, string> { [RecommendedSettings.ProfileKey(path)] = stable ? "tablet" : "vmulti" };
        Assert.Equal(!stable, RecommendedSettings.EntryNeedsPen(path, routes, editions));
        Assert.Equal("other", RecommendedSettings.GameKey("other", path, editions));
        editions.Remember(path, null);
        Assert.NotEqual(stable, RecommendedSettings.EntryNeedsPen(path, null, editions));
    }

    [Fact]
    public void MetadataChecksOnlyTargetLocalOsuExecutables()
    {
        Assert.Null(OsuEditions.Identify("osu!", "unknown.dll"));
        Assert.Null(OsuEditions.Identify("not osu!(lazer)", "osu!.dll"));
        Assert.False(OsuEditions.CanInspect("//server/share/osu!.exe"));
        Assert.False(OsuEditions.CanInspect("osu!.exe"));
        Assert.False(OsuEditions.CanInspect("D:/Game/Estella.exe"));
        Assert.True(OsuEditions.CanInspect("D:/Portable/OSU!.EXE"));
    }

    [Fact]
    public void DriverAdviceUsesTheActualRoutingRulesForPathsAndGames()
    {
        var game = @"C:\Games\osu!\osu!.exe";
        Assert.True(RecommendedSettings.EntryNeedsPen(game, null));
        Assert.True(RecommendedSettings.EntryNeedsPen("INARI.EXE", null));
        Assert.False(RecommendedSettings.EntryNeedsPen(@"D:\osulazer\current\osu!.exe", null));
        var routes = new Dictionary<string, string> { [RecommendedSettings.ProfileKey(game)] = "tablet" };
        Assert.False(RecommendedSettings.EntryNeedsPen(game, routes));
        routes["osu-lazer"] = "vmulti";
        Assert.True(RecommendedSettings.EntryNeedsPen("osu-lazer.exe", routes));
    }

    [Fact]
    public void ExactPathWinsAndNamesRemainACompatibleFallback()
    {
        var key = RecommendedSettings.ProfileKey(@"D:\A\game.exe");
        var map = new System.Collections.Generic.Dictionary<string, string>
        {
            [key] = "tablet",
            ["game"] = "vmulti"
        };
        Assert.NotEqual(key, RecommendedSettings.ProfileKey(@"D:\B\game.exe"));
        Assert.False(RecommendedSettings.NeedsVirtualPen("game", @"D:\A\GAME.exe", map));
        Assert.True(RecommendedSettings.NeedsVirtualPen("game", @"D:\B\game.exe", map));
        Assert.True(RecommendedSettings.NeedsVirtualPen("game", null, map));
    }

    [Fact]
    public void OverridesStayLocalToTheGame()
    {
        var map = new System.Collections.Generic.Dictionary<string, string> { ["osu-stable"] = "tablet", ["osu-lazer"] = "vmulti" };
        Assert.False(RecommendedSettings.NeedsVirtualPen("osu!", @"C:\Games\osu!\osu!.exe", map));
        Assert.True(RecommendedSettings.NeedsVirtualPen("osu!", @"D:\osulazer\osu!.exe", map));
        Assert.True(RecommendedSettings.NeedsVirtualPen("estella", null, map));
        map.Clear();
        Assert.False(RecommendedSettings.NeedsVirtualPen("osu-lazer.exe", null, map));
    }

    [Fact]
    public void AFreshProfileIsTheRecommendation()
    {
        // defaults in AppSettings are the recommendation: nothing to apply on a new install
        var osuNames = RecommendedSettings.Whitelist;

        Assert.Contains("osu!.exe", osuNames);
        Assert.Contains("osu!lazer.exe", osuNames);
        Assert.Equal(100, RecommendedSettings.AreaWidth);
        Assert.Equal(100, RecommendedSettings.AreaHeight);
        Assert.Equal(0, RecommendedSettings.RotationDegrees);
        Assert.False(RecommendedSettings.InvertX);
        Assert.False(RecommendedSettings.InvertY);
        Assert.True(RecommendedSettings.SuppressNativeMouseMove);
        Assert.Equal(ActivationPolicy.Whitelist, RecommendedSettings.ActivationMode);
    }

    [Fact]
    public void TheButtonAndTheDefaultsReadTheSameSource()
    {
        var directory = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
        while (directory is not null && !System.IO.File.Exists(System.IO.Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);

        var window = System.IO.File.ReadAllText(System.IO.Path.Combine(directory!.FullName, "src",
            "Touchpad2Tablet.App", "MainWindow.xaml.cs"));
        var settings = System.IO.File.ReadAllText(System.IO.Path.Combine(directory.FullName, "src",
            "Touchpad2Tablet.App", "SettingsTypes.cs"));

        // no second copy of the numbers: the button must not hard-code them again
        Assert.DoesNotContain("osu!lazer.exe", window);
        Assert.DoesNotContain("osu!lazer.exe", settings);
        Assert.Contains("RecommendedSettings.Whitelist", window);
        Assert.Contains("RecommendedSettings.Whitelist", settings);
    }

    [Fact]
    public void TheAreaIsTheWholePad()
    {
        Assert.Equal(0, RecommendedSettings.AreaLeft);
        Assert.Equal(0, RecommendedSettings.AreaTop);
        Assert.Equal(100, RecommendedSettings.AreaLeft + RecommendedSettings.AreaWidth);
        Assert.Equal(100, RecommendedSettings.AreaTop + RecommendedSettings.AreaHeight);
    }

    [Fact]
    public void GameLabelsUseOnlyEnoughFoldersToIdentifyEachCopy()
    {
        string[] entries = [@"D:\Games\A\current\osu!.exe", @"D:\Games\B\Current\osu!.exe",
            @"C:\Games\A\current\osu!.exe", @"D:\Other\osu!.exe", "game.exe", @"C:\play.exe"];
        var labels = GameLabels.ForEntries(entries).ToArray();
        Assert.Equal(entries, labels.Select(x => x.Entry));
        Assert.Equal(new[] { @"osu! · D:\Games\A\current", @"osu! · B\Current",
            @"osu! · C:\Games\A\current", "osu! · Other", "game", "play · C:" },
            labels.Select(x => x.Label));
    }
}
