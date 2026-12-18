using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class GameRoutingTests
{
    [Fact]
    public void CachedDecisionRemainsScopedToTheExactInstallationAndMode()
    {
        const string path = "D:/Games/A/Game.exe";
        var rules = new GameRouting([path], ["game.exe"],
            new Dictionary<string, string> { [RecommendedSettings.ProfileKey(path)] = "tablet" }, new());
        var exact = rules.Resolve("Whitelist", "Game", path, false);
        Assert.True(exact.Active);
        Assert.Equal("tablet", exact.Override);
        Assert.False(exact.UsesPen);
        Assert.False(rules.Resolve("Whitelist", "Game", "D:/Games/B/Game.exe", false).Active);
        Assert.False(rules.Resolve("Whitelist", "Game", null, false).Active);
        Assert.False(rules.Resolve("Blacklist", "Game", path, false).Active);
        Assert.False(rules.Resolve("AlwaysOn", null, null, false).Active);
        Assert.True(rules.Resolve("AlwaysOn", null, null, true).Active);
        Assert.True(rules.Resolve("Blacklist", "Editor", null, false).UsesPen);
        Assert.False(rules.Resolve("Blacklist", "Game", null, false).Active);
        Assert.Equal(exact, rules.Resolve("Whitelist", "Game", path, false));
    }

    [Fact]
    public void ReplacingRulesUpdatesBothTheLiveDecisionAndIdleDriverAdvice()
    {
        const string path = "D:/Portable/osu!.exe";
        var editions = new OsuEditions();
        var outputs = new Dictionary<string, string>();
        void Check(bool pen)
        {
            var rules = new GameRouting([path], [], outputs, editions);
            Assert.Equal(pen, rules.Resolve("Whitelist", "osu!", path, false).UsesPen);
            Assert.Equal(new DriverNeeds(pen, !pen), rules.Drivers);
        }
        Check(true);
        editions.Remember(path, true);
        Check(false);
        outputs["osu-lazer"] = "vmulti";
        Check(true);
        outputs[RecommendedSettings.ProfileKey(path)] = "tablet";
        Check(false);
    }

    [Fact]
    public void RepeatedExactPathPollingAndDriverAdviceDoNotAllocate()
    {
        var paths = Enumerable.Range(1, 40).Select(i => $"D:/Games/{i}/Game.exe").ToList();
        var rules = new GameRouting(paths, [],
            new Dictionary<string, string> { [RecommendedSettings.ProfileKey(paths[^1])] = "tablet" }, new());
        int Poll()
        {
            int hits = 0;
            for (int i = 0; i < 10000; i++)
                if (rules.Resolve("Whitelist", "Game", paths[^1], false).Override == "tablet" && rules.Drivers.Tablet)
                    hits++;
            return hits;
        }
        Assert.Equal(10000, Poll());
        var before = GC.GetAllocatedBytesForCurrentThread();
        var hits = Poll();
        var bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(10000, hits);
        Assert.Equal(0L, bytes);
    }
}
