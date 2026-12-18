namespace Touchpad2Tablet.Core.Input;

/// <summary>UI thread only. Replace when lists, output preferences or edition metadata change.</summary>
public sealed class GameRouting(
    IReadOnlyCollection<string> whitelist,
    IReadOnlyCollection<string> blacklist,
    IReadOnlyDictionary<string, string> outputs,
    OsuEditions editions,
    bool estellaTablet = false)
{
    public readonly record struct Decision(bool Active, string Game, string? Override, bool UsesPen);

    private (string? Mode, string? Process, string? Path, bool Own)? last;
    private Decision decision;
    private DriverNeeds? drivers;

    public DriverNeeds Drivers => drivers ??= RecommendedSettings.DriversForGames(whitelist, outputs, editions, estellaTablet);

    public Decision Resolve(string? mode, string? process, string? path, bool own)
    {
        if (last is { } key && key.Mode == mode && key.Own == own && key.Process == process && key.Path == path)
            return decision;

        bool active = ActivationPolicy.ShouldActivate(mode, process, path, own, whitelist, blacklist);
        var game = active ? RecommendedSettings.GameKey(process, path, editions) : "";
        var route = active ? RecommendedSettings.ResolveOverride(game, path, outputs) : null;
        decision = new(active, game, route, active && RecommendedSettings.UsesPen(game, route, estellaTablet));
        last = (mode, process, path, own);
        return decision;
    }
}
