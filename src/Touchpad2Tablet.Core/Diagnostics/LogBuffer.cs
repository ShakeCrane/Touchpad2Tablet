using System;
using System.Collections.Generic;

namespace Touchpad2Tablet.Core.Diagnostics;

/// <summary>
/// A bounded buffer between the code that logs and the thread that writes the file.
///
/// Logging used to be a synchronous file append behind a process-wide lock, and the frame thread wrote to it: a
/// slow disk (or an antivirus scan) turned into a stutter in the pen, and the UI thread competed for the same lock.
/// The buffer makes a log call allocation-cheap and lock-free from the caller's point of view, and drops the oldest
/// lines when the disk cannot keep up instead of growing without limit.
/// </summary>
public sealed class LogBuffer
{
    private readonly Queue<string> _lines = new();
    private readonly object _sync = new();
    private readonly int _capacity;

    public LogBuffer(int capacity = 2000)
    {
        if (capacity < 1)
            throw new ArgumentOutOfRangeException(nameof(capacity));

        _capacity = capacity;
    }

    /// <summary>Lines currently waiting to be written.</summary>
    public int Count
    {
        get
        {
            lock (_sync)
                return _lines.Count;
        }
    }

    /// <summary>Lines dropped because the writer could not keep up. Reported in the log itself once.</summary>
    public long Dropped { get; private set; }

    public void Add(string line)
    {
        lock (_sync)
        {
            if (_lines.Count >= _capacity)
            {
                _lines.Dequeue();
                Dropped++;
            }

            _lines.Enqueue(line);
        }
    }

    /// <summary>Takes everything that is waiting, oldest first.</summary>
    public IReadOnlyList<string> Drain()
    {
        lock (_sync)
        {
            if (_lines.Count == 0)
                return Array.Empty<string>();

            var batch = new List<string>(_lines.Count);
            while (_lines.Count > 0)
                batch.Add(_lines.Dequeue());

            return batch;
        }
    }
}
