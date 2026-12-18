using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class EstellaSettingsTests
{
    [Theory]
    [InlineData("[game]\nraw_input=true\nembedded_tablet=true\n[graphics]\nembedded_tablet=false", true)]
    [InlineData("[game]\r\n embedded_tablet = false \r\n", false)]
    [InlineData("[game]\nembedded_tablet_area_imported=true\n[other]\nembedded_tablet=true", null)]
    [InlineData("[game]\n;embedded_tablet=true\nembedded_tablet=unknown", null)]
    public void OnlyReadTheGameTabletFlag(string text, bool? expected)
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, text);
            Assert.Equal(expected, EstellaSettings.ReadTabletMode(file));
            Assert.Equal(text, File.ReadAllText(file));
        }
        finally { File.Delete(file); }
        Assert.Null(EstellaSettings.ReadTabletMode(file));
    }

    [Theory]
    [InlineData(false, null, null, true)]
    [InlineData(true, null, null, false)]
    [InlineData(true, "vmulti", null, true)]
    [InlineData(true, "tablet", "vmulti", true)]
    [InlineData(false, "vmulti", "tablet", false)]
    public void EstellaDriverAdviceMatchesLiveOutput(bool enabled, string? game, string? exact, bool pen)
    {
        const string path = "D:/Steam/Estella Demo/estella.exe";
        var outputs = new Dictionary<string, string>();
        if (game != null) outputs["estella"] = game;
        if (exact != null) outputs[RecommendedSettings.ProfileKey(path)] = exact;
        var routing = new GameRouting([path], [], outputs, new(), enabled);
        var decision = routing.Resolve("Whitelist", "Estella", path, false);
        Assert.True(decision.Active);
        Assert.Equal(pen, decision.UsesPen);
        Assert.Equal(exact ?? game, decision.Override);
        Assert.Equal(new DriverNeeds(pen, !pen), routing.Drivers);
        Assert.False(routing.Resolve("Whitelist", "Estella", "D:/Other/Estella.exe", false).Active);
        Assert.True(routing.Resolve("AlwaysOn", "estella-editor", null, false).UsesPen);
        Assert.True(routing.Resolve("AlwaysOn", "INARI", null, false).UsesPen);
        Assert.True(routing.Resolve("AlwaysOn", "osu!", "D:/stable/osu!.exe", false).UsesPen);
        Assert.False(routing.Resolve("AlwaysOn", "osu!", "D:/lazer/osu!.exe", false).UsesPen);
    }
}
