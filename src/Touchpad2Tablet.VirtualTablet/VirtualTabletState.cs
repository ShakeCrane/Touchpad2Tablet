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
    private readonly Queue<byte[]> _pending = new();

    /// <summary>
    /// Reports that were overtaken by newer ones because the client stopped draining. A non-zero value here means the
    /// game was not reading, which is a different problem from "we never produced anything".
    /// </summary>
    public long DroppedCount { get; private set; }

    // A pen that is not on the tablet: no tip, no pressure and out of proximity.
    private byte[] _latest = TabletPenReport.Build(0, 0, tipDown: false, pressure: 0, inRange: false);
    private long _version;
    private TaskCompletionSource _published = CreateSignal();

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
                return (byte[])_latest.Clone();
        }
    }

    /// <summary>Builds and publishes one pen report.</summary>
    public void Publish(ushort x, ushort y, bool tipDown, ushort pressure, bool inRange = true) =>
        PublishReport(TabletPenReport.Build(x, y, tipDown, pressure, inRange));

    /// <summary>Publishes an already built HID report, e.g. one handed over by another producer.</summary>
    public void PublishReport(ReadOnlyMemory<byte> report)
    {
        if (report.IsEmpty)
            throw new ArgumentException("A HID report needs at least one byte.", nameof(report));

        var copy = report.ToArray();
        TaskCompletionSource signal;
        lock (_gate)
        {
            _version++;
            _latest = copy;
            _pending.Enqueue(copy);
            while (_pending.Count > MaxPendingReports)
            {
                _pending.Dequeue();
                // Counted, because this is the one place a sample can vanish without any other trace: the queue is
                // unpublished, so a client that stops draining loses the oldest positions silently.
                DroppedCount++;
            }

            signal = _published;
            _published = CreateSignal();
        }

        // Completed outside the lock so a waiting server thread can resume immediately.
        signal.TrySetResult();
    }

    /// <summary>
    /// Waits for the next report that has not been handed to an interrupt IN URB yet. Reports
    /// published while nothing was waiting stay queued, so a burst is delivered in order.
    /// </summary>
    public async Task<byte[]> WaitForReportAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Task signal;
            lock (_gate)
            {
                if (_pending.Count > 0)
                    return _pending.Dequeue();

                signal = _published.Task;
            }

            // Cancellation belongs to the connection: a closed socket ends the wait.
            await signal.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private static TaskCompletionSource CreateSignal() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}
