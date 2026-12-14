using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class GameDisplayTests
{
    [Theory]
    [InlineData(-1920, 0, 0, 1080, -1920, 0, 3840, 1080, .25, .5)]
    [InlineData(0, 0, 1920, 1080, -1920, 0, 3840, 1080, .75, .5)]
    [InlineData(0, -1080, 1920, 0, 0, -1080, 1920, 2160, .5, .25)]
    [InlineData(0, 0, 3072, 1920, 0, 0, 3072, 1920, .5, .5)]
    public void VirtualPenCentreFollowsGame(int l, int t, int r, int b,
        int x, int y, int width, int height, double expectedX, double expectedY)
    {
        var screen = GameDisplay.Create(l, t, r, b, x, y, width, height);
        Assert.NotNull(screen);
        Assert.Equal((expectedX, expectedY), screen!.Map((.5, .5)));
        Assert.Equal(screen.Map((0, 1)), screen.Map((-1, 2)));
    }

    [Fact]
    public void IgnoreStaleScreenAfterUnplug()
    {
        Assert.Null(GameDisplay.Create(1920, 0, 3840, 1080, 0, 0, 1920, 1080));
        Assert.Null(GameDisplay.Create(0, 0, 0, 0, 0, 0, 0, 0));
    }

    [Fact]
    public void PrecisionGamesOnly()
    {
        Assert.Contains("Inari.exe", RecommendedSettings.Whitelist);
        Assert.True(RecommendedSettings.NeedsVirtualPen("Inari", null));
        foreach (var other in new[] { "MuseDash.exe", "Rhythm Doctor.exe", "A Dance of Fire and Ice.exe", "UnityCrashHandler64.exe" })
            Assert.False(ActivationPolicy.Matches(other[..^4], null, RecommendedSettings.Whitelist));
        Assert.True(RecommendedSettings.IsOriginalGameList(new[] { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe", "estella.exe" }));
        Assert.False(RecommendedSettings.IsOriginalGameList(new[] { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe", "custom.exe" }));
    }
}
