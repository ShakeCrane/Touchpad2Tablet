namespace Touchpad2Tablet.Core.Update;

/// <summary>
/// Compares the tag of a published release against the running build. Kept free of UI and network so the
/// rules can be tested directly: getting these wrong means either nagging about an update that does not
/// exist or silently hiding a real one.
/// </summary>
public static class ReleaseVersion
{
    /// <summary>
    /// True when <paramref name="tag"/> (for example "v1.2.0") names a newer release than
    /// <paramref name="current"/>. Anything that cannot be parsed as a version is treated as "not newer",
    /// because a malformed tag must never produce an update prompt.
    /// </summary>
    public static bool IsNewer(string? tag, Version current)
    {
        if (current is null)
            throw new ArgumentNullException(nameof(current));

        if (string.IsNullOrWhiteSpace(tag))
            return false;

        var text = tag.Trim();
        if (text.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            text = text[1..];

        // Drop a pre-release suffix such as "-beta.1": releases of this project do not use them, and
        // comparing them as numbers would be wrong.
        var dash = text.IndexOf('-', StringComparison.Ordinal);
        if (dash > 0)
            text = text[..dash];

        var parts = text.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2
            || !int.TryParse(parts[0], out var major)
            || !int.TryParse(parts[1], out var minor))
        {
            return false;
        }

        var build = parts.Length > 2 && int.TryParse(parts[2], out var parsedBuild) ? parsedBuild : 0;
        var remote = new Version(major, minor, build);
        return remote > new Version(current.Major, current.Minor, Math.Max(0, current.Build));
    }

    /// <summary>Short "major.minor.build" form of a version, for messages.</summary>
    public static string Format(Version version) =>
        $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
}
