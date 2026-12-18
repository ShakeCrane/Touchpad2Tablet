using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Touchpad2Tablet.Core.Input;

public static class GameLabels
{
    // Use the shortest unique directory suffix for copies of the same executable.
    public static IEnumerable<(string Entry, string Label)> ForEntries(IEnumerable<string> entries)
    {
        var items = entries.Select(entry => (
            Entry: entry,
            Name: Path.GetFileNameWithoutExtension(entry),
            Folders: ActivationPolicy.LooksLikePath(entry)
                ? Path.GetDirectoryName(entry)?.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>()
                : Array.Empty<string>())).ToArray();
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var suffix = "";
            for (int i = item.Folders.Length - 1; i >= 0; i--)
            {
                suffix = item.Folders[i] + "\\" + suffix;
                var key = suffix + item.Name;
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }
        foreach (var item in items)
        {
            var suffix = "";
            for (int i = item.Folders.Length - 1; i >= 0; i--)
            {
                suffix = item.Folders[i] + "\\" + suffix;
                if (counts[suffix + item.Name] == 1) break;
            }
            yield return (item.Entry, suffix.Length == 0 ? item.Name : $"{item.Name} · {suffix[..^1]}");
        }
    }
}
