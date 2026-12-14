namespace AsusTouchpad;

/// <summary>Only the Raw Input thread may choose a source. The UI may read the winner.</summary>
public sealed class TouchpadSession
{
    private readonly TouchpadDevice[] candidates;
    private readonly HashSet<nint> removed = new();
    private volatile TouchpadDevice active;
    private bool locked;

    public TouchpadSession(TouchpadDevice preferred, IEnumerable<TouchpadDevice>? alternatives = null)
    {
        active = preferred;
        candidates = alternatives?.Where(d => d.Handle != 0 && d.Handle != preferred.Handle).ToArray()
            ?? Array.Empty<TouchpadDevice>();
        locked = candidates.Length == 0;
    }

    public TouchpadDevice Active => active;

    public TouchpadDevice? Resolve(nint handle)
    {
        if (removed.Contains(handle)) return null;
        if (active.Handle == handle) return active;
        if (!locked)
            foreach (var candidate in candidates)
                if (candidate.Handle == handle) return candidate;
        return null;
    }

    public bool Accept(TouchpadDevice source, TouchFrame frame, bool allowSelection)
    {
        if (!locked && allowSelection && frame.Points.Count > 0)
        {
            if (Resolve(source.Handle) != source) return false;
            active = source;
            locked = true;
        }
        return source == active && !removed.Contains(source.Handle);
    }

    public bool Remove(nint handle)
    {
        if (Resolve(handle) == null) return false;
        removed.Add(handle);
        if (active.Handle != handle) return false;
        locked = true;
        return true;
    }
}
