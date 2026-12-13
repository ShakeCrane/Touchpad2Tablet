namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// An interrupt IN URB the host is waiting on. It keeps the fields a completion echoes back, so the
/// pending queue does not have to hold the raw 48-byte request.
/// </summary>
public readonly record struct PendingUrb(
    uint SequenceNumber, uint DeviceId, uint Direction, uint Endpoint, int BufferLength, int StartFrame)
{
    /// <summary>Re-labels this request as a completion of the given command.</summary>
    public UsbIpUrbHeader ToHeader(uint command) =>
        new(command, SequenceNumber, DeviceId, Direction, Endpoint);
}

/// <summary>
/// The queue of submitted interrupt IN URBs, ordered by submission, plus the bookkeeping an UNLINK
/// needs: a URB that is no longer queued was already completed or already cancelled, and answering
/// that case differently from a live cancellation is what keeps the host's bookkeeping honest.
/// </summary>
public sealed class UrbTracker
{
    private readonly object _gate = new();
    private readonly LinkedList<PendingUrb> _order = new();
    private readonly Dictionary<uint, LinkedListNode<PendingUrb>> _bySequence = new();

    /// <summary>Number of URBs still waiting for data.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
                return _bySequence.Count;
        }
    }

    /// <summary>
    /// How many waiting URBs are kept. A real HID client keeps one interrupt IN in flight, so this is far above any
    /// legitimate use; it exists so a misbehaving client cannot grow this table without limit.
    /// </summary>
    public const int MaxPending = 64;

    /// <summary>True once the table is full: the caller should refuse the submission instead of queueing more.</summary>
    public bool IsFull
    {
        get
        {
            lock (_gate)
                return _bySequence.Count >= MaxPending;
        }
    }

    /// <summary>Records a newly submitted URB. A repeated sequence number replaces the older entry.</summary>
    /// <returns>False when the table is full and the URB was not recorded.</returns>
    public bool Add(PendingUrb urb)
    {
        lock (_gate)
        {
            if (_bySequence.Remove(urb.SequenceNumber, out var existing))
                _order.Remove(existing);
            else if (_bySequence.Count >= MaxPending)
                return false;

            _bySequence[urb.SequenceNumber] = _order.AddLast(urb);
            return true;
        }
    }

    /// <summary>Looks at the oldest waiting URB without taking it out of the queue.</summary>
    public bool TryPeekOldest(out PendingUrb urb)
    {
        lock (_gate)
        {
            if (_order.First is { } first)
            {
                urb = first.Value;
                return true;
            }

            urb = default;
            return false;
        }
    }

    /// <summary>
    /// Takes the oldest waiting URB out of the queue and returns it, so it can be completed.
    /// </summary>
    public bool TryTakeOldest(out PendingUrb urb)
    {
        lock (_gate)
        {
            if (_order.First is not { } first)
            {
                urb = default;
                return false;
            }

            _order.RemoveFirst();
            _bySequence.Remove(first.Value.SequenceNumber);
            urb = first.Value;
            return true;
        }
    }

    /// <summary>
    /// Cancels the URB with the given sequence number. Returns <see langword="false"/> when nothing
    /// is queued under that number, which is the already-completed or already-cancelled case.
    /// </summary>
    public bool TryCancel(uint sequenceNumber)
    {
        lock (_gate)
        {
            if (!_bySequence.Remove(sequenceNumber, out var node))
                return false;

            _order.Remove(node);
            return true;
        }
    }

    /// <summary>Drops every waiting URB, which is what a closed connection needs.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _order.Clear();
            _bySequence.Clear();
        }
    }
}
