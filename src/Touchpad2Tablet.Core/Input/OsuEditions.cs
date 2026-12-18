using System.Diagnostics;

namespace Touchpad2Tablet.Core.Input;

/// <summary>Local product metadata distinguishes two clients that both run as osu!.exe.
/// Only the window thread updates this per-window cache. No file reads during routing.</summary>
public sealed class OsuEditions
{
    private readonly Dictionary<string, bool> known = new(StringComparer.OrdinalIgnoreCase);

    public static bool CanInspect(string? path) =>
        path is { Length: > 3 } && char.IsAsciiLetter(path[0]) && path[1] == ':'
        && Path.IsPathFullyQualified(path)
        && Path.GetFileName(path.AsSpan()).Equals("osu!.exe", StringComparison.OrdinalIgnoreCase);

    public static bool? Identify(string? product, string? original)
    {
        if (string.Equals(product, "osu!(lazer)", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(product, "osu!", StringComparison.OrdinalIgnoreCase)
            && string.Equals(original, "osu!.exe", StringComparison.OrdinalIgnoreCase)) return false;
        return null;
    }

    // Called on a worker only. Never launch a file or use its product name to activate a rule.
    public static bool? Inspect(string path)
    {
        if (!CanInspect(path)) return null;
        try
        {
            if (new DriveInfo(path[..1]).DriveType != DriveType.Fixed) return null;
            var version = FileVersionInfo.GetVersionInfo(path);
            return Identify(version.ProductName, version.OriginalFilename);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
            or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null;
        }
    }

    public bool? Find(string? path) => path != null && known.TryGetValue(Key(path), out var lazer) ? lazer : null;

    public void Remember(string path, bool? lazer)
    {
        var key = Key(path);
        if (lazer.HasValue) known[key] = lazer.Value;
        else known.Remove(key);
    }

    private static string Key(string path) => path.Replace('/', Path.DirectorySeparatorChar);
}
