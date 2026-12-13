using System;
using System.Diagnostics;
using System.IO;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// Finds a second copy of the program on disk.
///
/// The single-instance lock is machine-wide and version-free, so two copies in different folders take turns owning it:
/// the one that happens to be running keeps the old build in front, and the freshly installed one looks like it did
/// nothing. Installing to a different folder (a portable unzip, a different user scope) leaves exactly that state, and
/// nothing in the program ever mentioned it.
/// </summary>
public static class DuplicateCopy
{
    /// <summary>
    /// Where a second copy is likely to live, newest first: the folder this build runs from is skipped. Only paths are
    /// inspected, nothing is read from them.
    /// </summary>
    public static string? FindOther(string currentPath, params string[] candidates)
    {
        if (string.IsNullOrWhiteSpace(currentPath))
            return null;

        var current = SafeFullPath(currentPath);

        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate))
                continue;

            if (SafeFullPath(candidate).Equals(current, StringComparison.OrdinalIgnoreCase))
                continue;

            return candidate;
        }

        return null;
    }

    private static string SafeFullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            return path;
        }
    }
}
