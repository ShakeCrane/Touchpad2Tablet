import io

p = r'src\Touchpad2Tablet.TouchpadInput\GenericTouchpad.cs'
s = io.open(p, encoding='utf-8').read()

start = s.find('    public TouchFrame? Push(uint count, uint? timestamp, List<(TouchPoint Point, bool Active)> slots)')
end = s.find('\n    }', start) + len('\n    }')
assert start > 0 and end > start

new = '''    /// <summary>
    /// Turns the decoded slots of one or more reports into a frame.
    ///
    /// Contracts across vendors differ in every direction that matters here: some devices set
    /// <paramref name="count"/> only for multi-touch gestures and report 0 for a single finger, some put the
    /// contact count inside every contact collection, and hybrid devices send one contact per report. The
    /// rule that survives all of that is to trust the slots that are actually in range and use the count
    /// only as a hint about how many more reports belong to the same scan.
    /// </summary>
    public TouchFrame? Push(uint count, uint? timestamp, List<(TouchPoint Point, bool Active)> slots)
    {
        if (count > 127)
        {
            pending.Clear();
            expected = 0;
            return new(new(), 0, timestamp);
        }

        var actives = slots.Where(slot => slot.Active).ToList();

        if (actives.Count == 0)
        {
            // Nothing in range: a lift, whatever the device claims about the contact count.
            pending.Clear();
            expected = 0;
            scan = timestamp;
            return new(new(), 0, timestamp);
        }

        // Never report fewer contacts than are in range: a device whose count lags behind its slots would
        // otherwise produce "1 contact" frames carrying two points, which the app rejects outright.
        var target = (uint)Math.Max(actives.Count, (int)count);

        // Hybrid devices send several reports for one scan; a new scan time or a stale batch starts over.
        var continuing = expected == target
            && pending.Count > 0
            && pending.Count < target
            && SameScan(timestamp)
            && Environment.TickCount64 - started <= 100;

        if (!continuing)
        {
            pending.Clear();
            expected = target;
            scan = timestamp;
            started = Environment.TickCount64;
        }

        pending.AddRange(actives);
        if (pending.Count < target)
            return null;

        var points = pending.Select(slot => slot.Point).ToList();
        pending.Clear();
        expected = 0;

        if (points.Select(point => point.Id).Distinct().Count() != points.Count)
            return new(new(), 0, timestamp);

        return new(points, (uint)points.Count, timestamp);
    }

    bool SameScan(uint? timestamp) =>
        scan.HasValue ? timestamp.HasValue && scan.Value == timestamp.Value : !timestamp.HasValue;'''

s = s[:start] + new + s[end:]
io.open(p, 'w', encoding='utf-8', newline='').write(s)
print('frame assembly now trusts the contacts in range')
