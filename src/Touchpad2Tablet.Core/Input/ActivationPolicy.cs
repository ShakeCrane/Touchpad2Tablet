using System.IO;

namespace Touchpad2Tablet.Core.Input;

/// <summary>
/// Decides whether the pen output should be live for the given foreground application. Pure logic on
/// purpose: the window feeds it what it observed, so every rule here is unit testable without Win32.
/// </summary>
public static class ActivationPolicy
{
    public const string AlwaysOn = "AlwaysOn";
    public const string Whitelist = "Whitelist";
    public const string Blacklist = "Blacklist";
    public const string AlwaysOff = "AlwaysOff";

    public static readonly string[] All = { AlwaysOn, Whitelist, Blacklist, AlwaysOff };

    /// <summary>True when <paramref name="mode"/> is one of the four known mode identifiers.</summary>
    public static bool IsKnown(string? mode) =>
        mode is not null && All.Any(m => string.Equals(m, mode, StringComparison.OrdinalIgnoreCase));

    /// <summary>Canonical spelling for a stored mode, falling back to the safe default.</summary>
    public static string Normalize(string? mode)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(candidate, mode, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        return Whitelist;
    }

    /// <summary>
    /// Decides whether the service should be active.
    /// </summary>
    /// <param name="mode">Stored activation mode; compared case-insensitively.</param>
    /// <param name="processName">Foreground process name without extension, or null when unknown.</param>
    /// <param name="executablePath">Foreground executable path, or null when it cannot be read.</param>
    /// <param name="isOwnProcess">True when the foreground window belongs to this application.</param>
    /// <param name="whitelist">Whitelist entries (path or bare executable name).</param>
    /// <param name="blacklist">Blacklist entries (path or bare executable name).</param>
    public static bool ShouldActivate(
        string? mode,
        string? processName,
        string? executablePath,
        bool isOwnProcess,
        IReadOnlyCollection<string> whitelist,
        IReadOnlyCollection<string> blacklist)
    {
        var normalized = Normalize(mode);

        if (normalized == AlwaysOff)
            return false;

        if (normalized == AlwaysOn)
        {
            // When our own window is in front the foreground is unreadable by design, and AlwaysOn
            // users expect the live preview to keep working. An *unknown* foreground (a locked
            // desktop, a protected process) is different: staying active there would keep a pen
            // mounted over a screen the user cannot see, so treat it as inactive.
            return isOwnProcess || processName is not null;
        }

        if (processName is null && executablePath is null)
            return false;

        return normalized == Whitelist
            ? Matches(processName, executablePath, whitelist)
            : !Matches(processName, executablePath, blacklist);
    }

    /// <summary>
    /// Matches a foreground application against configured entries. An entry that looks like a path is
    /// compared as a full path only: silently falling back to the file name would let any executable
    /// that happens to share a name match a rule the user wrote for a specific file.
    /// </summary>
    public static bool Matches(string? processName, string? executablePath, IReadOnlyCollection<string> entries)
    {
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry))
                continue;

            var trimmed = entry.Trim();
            if (LooksLikePath(trimmed))
            {
                if (!string.IsNullOrWhiteSpace(executablePath)
                    && string.Equals(NormalizePath(trimmed), NormalizePath(executablePath), StringComparison.OrdinalIgnoreCase))
                    return true;

                continue;
            }

            var configuredName = trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? trimmed[..^4]
                : trimmed;

            if (!string.IsNullOrWhiteSpace(configuredName)
                && !string.IsNullOrWhiteSpace(processName)
                && string.Equals(configuredName, processName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>True when the entry names a file rather than a bare executable name.</summary>
    public static bool LooksLikePath(string entry) =>
        entry.Contains(Path.DirectorySeparatorChar)
        || entry.Contains(Path.AltDirectorySeparatorChar)
        || entry.Contains(':');

    public static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim();
        }
    }
}
