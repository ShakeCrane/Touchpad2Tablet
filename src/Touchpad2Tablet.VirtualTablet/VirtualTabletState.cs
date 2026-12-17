using System.Buffers.Binary;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// The pen state shared by the thread that produces reports and the USB/IP server that turns them
/// into interrupt IN completions. Publishing only takes a short lock, so the input thread never
/// waits on a socket, and readers always receive their own copy of the bytes.
/// </summary>
public sealed class VirtualTabletState
{
    /// <summary>
    /// How many published reports are held for URBs that are not queued yet. The newest report is
    /// always kept, so a burst never loses the current pen position, and a client that stops
    /// draining loses the oldest samples instead of growing without bound — the coalescing a real
    /// tablet produces when the host polls slower than the pen moves.
    /// </summary>
    public const int MaxPendingReports = 16;

    private readonly object _gate = new();
    // The eight-byte tablet payload can travel by value. Preserve arbitrary caller reports too.
    private readonly record struct Report(ulong Data, byte[]? Other)
    {
        public static Report Copy(ReadOnlySpan<byte> bytes) => bytes.Length == sizeof(ulong)
            ? new(BinaryPrimitives.ReadUInt64LittleEndian(bytes), null)
            : new(0, bytes.ToArray());

        public byte[] ToArray()
        {
            if (Other != null) return (byte[])Other.Clone();
            var bytes = new byte[sizeof(ulong)];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes, Data);
            return bytes;
        }
    }

    private readonly Queue<Report> _pending = new(MaxPendingReports);

    /// <summary>
    /// Reports that were overtaken by newer ones because the client stopped draining. A non-zero value here means the
    /// client did not drain the queue fast enough. A burst alone can also cause this.
    /// </summary>
    public long DroppedCount { get { lock (_gate) return _droppedCount; } }
    private long _droppedCount;

    // A pen that is not on the tablet: no tip, no pressure and out of proximity.
    private Report _latest = Report.Copy(TabletPenReport.Build(0, 0, tipDown: false, pressure: 0, inRange: false));
    private long _version;
    private TaskCompletionSource? _published;

    /// <summary>Number of reports published so far, and 0 before the first one.</summary>
    public long Version
    {
        get
        {
            lock (_gate)
                return _version;
        }
    }

    /// <summary>
    /// A copy of the most recently published report, which is what a GET_REPORT request answers
    /// with before the next interrupt transfer completes.
    /// </summary>
    public byte[] CurrentReport
    {
        get
        {
            lock (_gate)
                return _latest.ToArray();
        }
    }

    /// <summary>Builds and publishes one pen report.</summary>
    public void Publish(ushort x, ushort y, bool tipDown, ushort pressure, bool inRange = true)
    {
        Span<byte> bytes = stackalloc byte[TabletPenReport.Length];
        TabletPenReport.Fill(bytes, x, y, tipDown, pressure, inRange);
        Enqueue(Report.Copy(bytes));
    }

    /// <summary>Publishes an already built HID report, e.g. one handed over by another producer.</summary>
    public void PublishReport(ReadOnlyMemory<byte> report)
    {
        if (report.IsEmpty)
            throw new ArgumentException("A HID report needs at least one byte.", nameof(report));

        Enqueue(Report.Copy(report.Span));
    }

    private void Enqueue(Report copy)
    {
        TaskCompletionSource? signal;
        lock (_gate)
        {
            _version++;
            _latest = copy;
            if (_pending.Count == MaxPendingReports)
            {
                _pending.Dequeue();
                // Counted, because this is the one place a sample can vanish without any other trace: the queue is
                // unpublished, so a client that stops draining loses the oldest positions silently.
                _droppedCount++;
            }

            _pending.Enqueue(copy);
            signal = _published;
            _published = null;
        }

        // Completed outside the lock so a waiting server thread can resume immediately.
        signal?.TrySetResult();
    }

    /// <summary>
    /// Waits for the next report that has not been handed to an interrupt IN URB yet. Reports
    /// published while nothing was waiting stay queued, so a burst is delivered in order.
    /// </summary>
    public async Task<byte[]> WaitForReportAsync(CancellationToken cancellationToken) =>
        (await WaitForTransferAsync(null, cancellationToken).ConfigureAwait(false)).Report!;

    internal async ValueTask<(PendingUrb Urb, byte[]? Report)> WaitForTransferAsync(
        UrbTracker? tracker, CancellationToken cancellationToken)
    {
        while (true)
        {
            Task signal;
            lock (_gate)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_pending.Count > 0)
                {
                    // UNLINK may have removed the last request while we waited. Only dequeue
                    // after claiming a live request, so a final lift survives cancellation.
                    PendingUrb urb = default;
                    if (tracker != null && !tracker.TryTakeOldest(out urb))
                        return default;

                    return (urb, _pending.Dequeue().ToArray());
                }

                signal = (_published ??= CreateSignal()).Task;
            }

            // Cancellation belongs to the connection: a closed socket ends the wait.
            await signal.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
