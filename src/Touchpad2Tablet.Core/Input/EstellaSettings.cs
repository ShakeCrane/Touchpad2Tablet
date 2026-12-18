namespace Touchpad2Tablet.Core.Input;

/// <summary>Read only the game's own choice of input device. Never modify its configuration.</summary>
public static class EstellaSettings
{
    public static bool? ReadTabletMode(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (file.Length > 65536) return null;
            using var reader = new StreamReader(file);
            bool inGame = false;
            while (reader.ReadLine() is { } raw)
            {
                var line = raw.AsSpan().Trim();
                if (line.StartsWith("["))
                    inGame = line.SequenceEqual("[game]");
                if (!inGame) continue;
                int separator = line.IndexOf('=');
                if (separator > 0 && line[..separator].Trim().SequenceEqual("embedded_tablet"))
                    return bool.TryParse(line[(separator + 1)..].Trim(), out var enabled) ? enabled : null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // Game not installed, busy saving, or inaccessible.
        }
        return null;
    }
}
