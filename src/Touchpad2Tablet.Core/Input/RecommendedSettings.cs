using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Input;

public readonly record struct DriverNeeds(bool Pen, bool Tablet);

/// <summary>
/// The settings that make the program work for an osu! player with no further tuning.
///
/// These numbers used to exist twice: once as the defaults of a fresh profile, and once inside the "应用推荐设置"
/// button. Two copies of the same decision is how a fresh install and a recommended setup drift apart, so the
/// values live here and both callers read them.
/// </summary>
public static class RecommendedSettings
{
    /// <summary>The programs an osu! player is likely to run.</summary>
    public static IReadOnlyList<string> Whitelist { get; } = new[] { "osu!.exe", "osu!lazer.exe", "osu-lazer.exe", "estella.exe", "Inari.exe" };

    // Treat an untouched 1.17 automatic profile as a preset only once.
    public static bool IsOriginalGameList(IReadOnlyList<string> names) =>
        names.Count == 4 && names[0] == "osu!.exe" && names[1] == "osu!lazer.exe"
        && names[2] == "osu-lazer.exe" && names[3] == "estella.exe";

    public static string GameKey(string? process, string? path, OsuEditions? editions = null)
    {
        var name = (process ?? "").Trim().ToLowerInvariant();
        if (name.EndsWith(".exe", System.StringComparison.Ordinal))
            name = name[..^4];
        return name switch
        {
            "osu!lazer" or "osu-lazer" => "osu-lazer",
            "osu!" when editions?.Find(path) ?? IsLazerPath(path) => "osu-lazer",
            "osu!" when !string.IsNullOrWhiteSpace(path) => "osu-stable",
            _ => name
        };
    }

    private static readonly string[] LazerFolders =
        ["lazer", "osulazer", "osu!lazer", "osu-lazer", "osu!-lazer",
         "osu lazer", "osu! lazer", "osu!(lazer)", "osu! (lazer)"];

    private static bool IsLazerFolder(ReadOnlySpan<char> folder)
    {
        if (folder.Length < 5 || folder[0] is not ('o' or 'O' or 'l' or 'L'))
            return false;
        // Portable and versioned installs often append "-portable" or a build number.
        foreach (var prefix in LazerFolders)
        {
            if (folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && (folder.Length == prefix.Length || folder[prefix.Length] is '-' or '_' or ' ' or '.' or '(' or '['))
                return true;
        }
        return false;
    }

    // The account name and unrelated folder names such as "Blazer" are not edition markers.
    internal static bool IsLazerPath(string? path)
    {
        var remaining = path.AsSpan();
        bool account = false;
        int separator;
        while ((separator = remaining.IndexOfAny('/', '\\')) >= 0)
        {
            var folder = remaining[..separator];
            remaining = remaining[(separator + 1)..];
            if (folder.IsEmpty) continue;
            if (!account && IsLazerFolder(folder))
                return true;
            account = folder.Equals("Users", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    public static string ProfileKey(string entry) =>
        ActivationPolicy.LooksLikePath(entry)
            ? ActivationPolicy.NormalizePath(entry.Trim()).ToLowerInvariant()
            : GameKey(entry, entry);

    public static string? Override(string? process, string? path, IReadOnlyDictionary<string, string>? overrides)
    {
        return ResolveOverride(GameKey(process, path), path, overrides);
    }

    public static string? ResolveOverride(string gameKey, string? path, IReadOnlyDictionary<string, string>? overrides)
    {
        if (overrides is not { Count: > 0 })
            return null;
        if (!string.IsNullOrWhiteSpace(path) && ActivationPolicy.LooksLikePath(path)
            && overrides.TryGetValue(ProfileKey(path), out var exact) && exact is "vmulti" or "tablet")
            return exact;
        return overrides.TryGetValue(gameKey, out var name) && name is "vmulti" or "tablet" ? name : null;
    }

    public static bool NeedsVirtualPen(string? process, string? path,
        IReadOnlyDictionary<string, string>? overrides = null, OsuEditions? editions = null, bool estellaTablet = false)
    {
        var game = GameKey(process, path, editions);
        return UsesPen(game, ResolveOverride(game, path, overrides), estellaTablet);
    }

    public static bool UsesPen(string game, string? route, bool estellaTablet = false) =>
        route is null ? game != "osu-lazer" && !(game == "estella" && estellaTablet) : route == "vmulti";

    public static bool EntryNeedsPen(string entry, IReadOnlyDictionary<string, string>? overrides, OsuEditions? editions = null, bool estellaTablet = false)
    {
        string trimmed = entry.Trim();
        int separator = Math.Max(trimmed.LastIndexOf('/'), trimmed.LastIndexOf('\\'));
        return NeedsVirtualPen(trimmed[(separator + 1)..], trimmed, overrides, editions, estellaTablet);
    }

    // Removing a path from the allowlist does not erase the saved output for that installation.
    // It is still active if a bare process name matches the executable.
    public static IEnumerable<string> RememberedPaths(IReadOnlyCollection<string> entries,
        IReadOnlyDictionary<string, string>? overrides)
    {
        if (overrides is null || entries.Count == 0) yield break;
        foreach (var (key, value) in overrides)
            if (value is "vmulti" or "tablet" && ActivationPolicy.LooksLikePath(key)
                && ActivationPolicy.Matches(Path.GetFileNameWithoutExtension(key), null, entries))
                yield return key;
    }

    public static DriverNeeds DriversForGames(IReadOnlyCollection<string> entries, IReadOnlyDictionary<string, string>? overrides, OsuEditions? editions = null, bool estellaTablet = false)
    {
        bool pen = false, tablet = false;
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry)) continue;
            if (EntryNeedsPen(entry, overrides, editions, estellaTablet)) pen = true;
            else tablet = true;

            // A bare osu!.exe rule activates both editions. An exact path only activates that file.
            var trimmed = entry.Trim();
            if (trimmed.Equals("osu!", StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("osu!.exe", StringComparison.OrdinalIgnoreCase))
            {
                if (NeedsVirtualPen("osu-lazer", null, overrides)) pen = true;
                else tablet = true;
            }
            if (pen && tablet) return new(true, true);
        }
        if (overrides is { Count: > 0 })
        {
            foreach (var path in RememberedPaths(entries, overrides))
            {
                if (overrides[path] == "vmulti") pen = true;
                else tablet = true;
                if (pen && tablet) break;
            }
        }
        return new(pen, tablet);
    }

    public const double AreaLeft = 0;
    public const double AreaTop = 0;
    public const double AreaWidth = 100;
    public const double AreaHeight = 100;

    public const double RotationDegrees = 0;
    public const bool InvertX = false;
    public const bool InvertY = false;

    /// <summary>Filtering the pad's own relative movement is what lets the pen own the cursor.</summary>
    public const bool SuppressNativeMouseMove = true;

    /// <summary>Only produce input while a whitelisted program is in front.</summary>
    public const string ActivationMode = ActivationPolicy.Whitelist;
}
