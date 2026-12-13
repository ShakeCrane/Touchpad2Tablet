using System.Net;
using System.Net.Sockets;

namespace Touchpad2Tablet.VirtualTablet;

/// <summary>
/// A user-mode USB/IP 1.1.1 server that exports one virtual HID pen tablet over a loopback TCP
/// socket, so a signed USB/IP client driver (vadimgrn/usbip-win2) enumerates it as real hardware.
/// No driver, no admin rights and no machine-global state: the listening socket is the only side
/// effect, and a malformed client only loses its own connection.
/// </summary>
public sealed class UsbIpServer : IAsyncDisposable
{
    /// <summary>Default USB/IP port; port 0 asks the operating system for an ephemeral one.</summary>
    public const int DefaultPort = 3240;

    /// <summary>Largest transfer buffer honoured, so a bogus length cannot exhaust memory.</summary>
    /// <summary>How many client sessions may be open at once. The real client uses two or three.</summary>
    private const int MaxConnections = 8;

    private const int MaxTransferLength = 1 << 20;

    /// <summary>Largest answer produced for one control request, including zero padding.</summary>
    private const int MaxControlDataLength = 4096;

    // Standard device requests, USB 2.0 section 9.4.
    private const byte StandardGetStatus = 0x00;
    private const byte StandardClearFeature = 0x01;
    private const byte StandardSetFeature = 0x03;
    private const byte StandardGetDescriptor = 0x06;
    private const byte StandardGetConfiguration = 0x08;
    private const byte StandardSetConfiguration = 0x09;
    private const byte StandardGetInterface = 0x0A;
    private const byte StandardSetInterface = 0x0B;

    // HID class requests, HID 1.11 section 7.2.
    private const byte HidGetReport = 0x01;
    private const byte HidGetProtocol = 0x03;
    private const byte HidSetReport = 0x09;
    private const byte HidSetIdle = 0x0A;
    private const byte HidSetProtocol = 0x0B;

    // bmRequestType values this device answers to.
    private const byte StandardHostToDevice = 0x00;
    private const byte StandardDeviceToHost = 0x80;
    private const byte StandardInterfaceToHost = 0x81;
    private const byte StandardEndpointToHost = 0x82;
    private const byte HidHostToDevice = 0x21;
    private const byte HidInterfaceToHost = 0xA1;
    private const byte DeviceToHostBit = 0x80;

    // wValue of a GET_DESCRIPTOR request addressed to an interface: type in the high byte.
    private const ushort DescriptorIndexHid = TabletDescriptors.DescriptorTypeHid << 8;
    private const ushort DescriptorIndexReport = TabletDescriptors.DescriptorTypeHidReport << 8;

    /// <summary>Report protocol, the only protocol this device supports.</summary>
    private const byte ReportProtocol = 1;

    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly object _startGate = new();
    private Task? _acceptLoop;
    private readonly List<Task> _connections = new();
    private bool _started;
    private int _disposed;
    private int _port;
    private long _devicesEnumerated;
    private long _submitsCompleted;
    private long _unlinksHandled;
    private long _reportsSent;
    private int _openConnections;

    /// <summary>
    /// Creates the server without binding it. Bind and listen with <see cref="Start"/>, then read
    /// <see cref="Port"/> to learn which port was assigned.
    /// </summary>
    /// <param name="port">TCP port to listen on, or 0 for an ephemeral one.</param>
    /// <param name="state">
    /// The state a producer publishes pen reports into; a fresh instance is created when omitted and
    /// exposed through <see cref="State"/>.
    /// </param>
    public UsbIpServer(int port = DefaultPort, VirtualTabletState? state = null)
    {
        if (port is < IPEndPoint.MinPort or > IPEndPoint.MaxPort)
            throw new ArgumentOutOfRangeException(nameof(port), port, "A TCP port is between 0 and 65535.");

        _listener = new TcpListener(IPAddress.Loopback, port);
        State = state ?? new VirtualTabletState();
    }

    /// <summary>The pen state the interrupt IN transfers report from.</summary>
    public VirtualTabletState State { get; }

    /// <summary>The bound port, and 0 before <see cref="Start"/>.</summary>
    public int Port => Volatile.Read(ref _port);

    /// <summary>How many DEVLIST replies announced the virtual device.</summary>
    public long DevicesEnumerated => Interlocked.Read(ref _devicesEnumerated);

    /// <summary>How many URB submissions were answered, stalls included.</summary>
    public long SubmitsCompleted => Interlocked.Read(ref _submitsCompleted);

    /// <summary>How many URB cancellations were answered.</summary>
    public long UnlinksHandled => Interlocked.Read(ref _unlinksHandled);

    /// <summary>How many interrupt IN completions carried a report.</summary>
    public long ReportsSent => Interlocked.Read(ref _reportsSent);

    /// <summary>
    /// True while at least one USB/IP session socket is open. The client keeps this socket for the
    /// whole attachment, so it dropping to false means the device was detached underneath us and
    /// publishing more reports is pointless.
    /// </summary>
    public bool HasClient => Volatile.Read(ref _openConnections) > 0;

    /// <summary>Binds the loopback port and starts accepting USB/IP clients.</summary>
    public void Start()
    {
        lock (_startGate)
        {
            if (_started)
                throw new InvalidOperationException("The USB/IP server has already been started.");

            // Exclusive use, not reuse: on Windows SO_REUSEADDR lets a second bind steal a port that is already
            // in use, so a second instance would look healthy while talking to nothing - and the caller would
            // tear down the device the first instance had attached. Failing loudly is the correct behaviour.
            _listener.ExclusiveAddressUse = true;

            var attempt = 0;
            while (true)
            {
                if (Volatile.Read(ref _disposed) != 0 || _shutdown.IsCancellationRequested)
                    throw new ObjectDisposedException(nameof(UsbIpServer), "stopped while starting");

                try
                {
                    _listener.Start();
                    break;
                }
                // Only a port that a previous session is still releasing is worth waiting for; anything else
                // (bad address family, missing permission) would just delay a real failure.
                catch (SocketException ex) when (++attempt < 10
                                                 && ex.SocketErrorCode is SocketError.AddressAlreadyInUse
                                                     or SocketError.AccessDenied)
                {
                    Trace?.Invoke($"bind attempt {attempt} failed on port {_port}: {ex.SocketErrorCode}");
                    // Waiting on the shutdown token means a stop request interrupts the retry instead of
                    // blocking it for the whole budget.
                    _shutdown.Token.WaitHandle.WaitOne(200);
                }
                catch (SocketException ex)
                {
                    Trace?.Invoke($"bind failed on port {_port} after {attempt + 1} attempt(s): {ex.SocketErrorCode}");
                    throw;
                }
            }
            Volatile.Write(ref _port, ((IPEndPoint)_listener.LocalEndpoint).Port);
            _started = true;
            _acceptLoop = Task.Run(() => AcceptLoopAsync(_shutdown.Token));
        }
    }

    /// <summary>Stops listening and closes the connection in use, if any.</summary>
    public async Task StopAsync()
    {
        Task? loop;
        lock (_startGate)
        {
            loop = _acceptLoop;
            if (!_shutdown.IsCancellationRequested)
                _shutdown.Cancel();
        }

        _listener.Stop();

        if (loop is not null)
        {
            try
            {
                await loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Cancellation is how the accept loop is asked to end.
            }
        }
    }

    /// <summary>Stops the server and releases the listening socket.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        await StopAsync().ConfigureAwait(false);
        _listener.Dispose();
        _shutdown.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception)
            {
                // The listener socket is gone; there is nothing left to accept on.
                return;
            }

            // A connection that never sends, or never reads its replies, would otherwise live forever: every one of
            // them runs its own completion loop drawing pen reports from the same queue, so a stale socket can quietly
            // steal the samples the real client should be receiving. The real client uses a handful.
            if (Volatile.Read(ref _openConnections) >= MaxConnections)
            {
                Trace?.Invoke("connection refused: too many open sessions");
                client.Dispose();
                continue;
            }

            try
            {
                // Connections run concurrently: the USB/IP client keeps its session socket open and
                // opens further sockets (for example while enumerating a device), so handling one
                // client inline would block every later connection. The device state is shared and
                // thread safe, and each socket owns its own request/URB bookkeeping.
                Interlocked.Increment(ref _openConnections);
                var handler = RunConnectionAsync(client, token);
                lock (_connections)
                    _connections.Add(handler);
                _ = handler.ContinueWith(
                    finished =>
                    {
                        lock (_connections)
                            _connections.Remove(finished);
                        Interlocked.Decrement(ref _openConnections);
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
            catch (Exception ex)
            {
                // A broken client must never stop the listener.
                Trace?.Invoke("listener: " + ex.GetType().Name + ": " + ex.Message);
            }
        }
    }

    /// <summary>Runs one client session and swallows its failure so the listener keeps accepting.</summary>
    private async Task RunConnectionAsync(TcpClient client, CancellationToken token)
    {
        Trace?.Invoke("connection opened");
        try
        {
            await HandleConnectionAsync(client, token).ConfigureAwait(false);
            Trace?.Invoke("connection closed normally");
        }
        catch (Exception ex)
        {
            // The client went away mid-session; nothing to do but let the socket close.
            Trace?.Invoke("connection failed: " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken token)
    {
        using var connection = client;
        connection.NoDelay = true;

        await using var stream = connection.GetStream();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var sendLock = new SemaphoreSlim(1, 1);
        using var pendingSignal = new SemaphoreSlim(0);
        var tracker = new UrbTracker();

        // Completions run on their own path so a pending URB never blocks the reader that has to
        // answer UNLINKs and new submissions.
        var completion = Task.Run(
            () => CompletionLoopAsync(stream, tracker, pendingSignal, sendLock, linked),
            CancellationToken.None);

        try
        {
            await ReadLoopAsync(stream, tracker, pendingSignal, sendLock, linked.Token).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Truncated, malformed or cancelled: this connection ends, the server keeps running.
        }
        finally
        {
            tracker.Clear();
            linked.Cancel();

            try
            {
                await completion.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // The completion path already decided this connection is over.
            }
        }
    }

    private async Task ReadLoopAsync(
        NetworkStream stream,
        UrbTracker tracker,
        SemaphoreSlim pendingSignal,
        SemaphoreSlim sendLock,
        CancellationToken token)
    {
        var prefix = new byte[UsbIpOpHeader.Size];
        var remainder = new byte[UsbIpSubmitHeader.Size - UsbIpOpHeader.Size];

        while (!token.IsCancellationRequested)
        {
            await ReadExactlyAsync(stream, prefix, token).ConfigureAwait(false);

            // An operation message starts with the protocol version 0x0111; a URB message starts
            // with its command, which is never a valid version.
            var operation = UsbIpOpHeader.Parse(prefix);
            if (operation.Version == UsbIpProtocol.Version)
            {
                await HandleOperationAsync(stream, operation, sendLock, token).ConfigureAwait(false);
                continue;
            }

            var command = UsbIpProtocol.ReadUInt32(prefix);
            await ReadExactlyAsync(stream, remainder, token).ConfigureAwait(false);

            var message = new byte[UsbIpSubmitHeader.Size];
            prefix.CopyTo(message, 0);
            remainder.CopyTo(message, UsbIpOpHeader.Size);

            switch (command)
            {
                case UsbIpProtocol.CommandSubmit:
                    await HandleSubmitAsync(stream, message, tracker, pendingSignal, sendLock, token)
                        .ConfigureAwait(false);
                    break;

                case UsbIpProtocol.CommandUnlink:
                    await HandleUnlinkAsync(stream, message, tracker, sendLock, token).ConfigureAwait(false);
                    break;

                default:
                    throw new InvalidDataException($"Unsupported USB/IP command 0x{command:X8}.");
            }
        }
    }

    private async Task HandleOperationAsync(
        NetworkStream stream, UsbIpOpHeader operation, SemaphoreSlim sendLock, CancellationToken token)
    {
        switch (operation.Command)
        {
            case UsbIpProtocol.OpRequestDevList:
                await SendAsync(stream, sendLock, BuildDevListReply(), token).ConfigureAwait(false);
                Interlocked.Increment(ref _devicesEnumerated);
                break;

            case UsbIpProtocol.OpRequestImport:
            {
                var requested = new byte[UsbIpDeviceInfo.BusIdLength];
                await ReadExactlyAsync(stream, requested, token).ConfigureAwait(false);

                if (!string.Equals(
                        UsbIpProtocol.ReadFixedAscii(requested), UsbIpProtocol.BusId, StringComparison.Ordinal))
                {
                    // An unknown busid is answered with the bare header and nothing else.
                    await SendAsync(
                            stream, sendLock, BuildOpReply(UsbIpProtocol.OpReplyImport, UsbIpProtocol.StatusError), token)
                        .ConfigureAwait(false);
                    break;
                }

                await SendAsync(stream, sendLock, BuildImportReply(), token).ConfigureAwait(false);
                break;
            }

            default:
                throw new InvalidDataException($"Unsupported USB/IP operation 0x{operation.Command:X4}.");
        }
    }

    private async Task HandleSubmitAsync(
        NetworkStream stream,
        byte[] message,
        UrbTracker tracker,
        SemaphoreSlim pendingSignal,
        SemaphoreSlim sendLock,
        CancellationToken token)
    {
        var submit = UsbIpSubmitHeader.Parse(message);
        if (submit.TransferBufferLength is < 0 or > MaxTransferLength)
            throw new InvalidDataException($"Rejected a {submit.TransferBufferLength}-byte transfer buffer.");

        // An OUT payload is part of the message, so it is drained even though this device has no
        // output reports and therefore nothing to do with the bytes.
        if (submit.Header.Direction == UsbIpProtocol.DirectionOut && submit.TransferBufferLength > 0)
            await DrainAsync(stream, submit.TransferBufferLength, token).ConfigureAwait(false);

        if (submit.Header.Endpoint == 0)
        {
            var (status, data) = ExecuteControlTransfer(submit);
            await SendSubmitReplyAsync(stream, sendLock, submit, status, data, token).ConfigureAwait(false);
            return;
        }

        if (submit.Header.Endpoint == UsbIpProtocol.InterruptEndpointNumber
            && submit.Header.Direction == UsbIpProtocol.DirectionIn)
        {
            var queued = tracker.Add(new PendingUrb(
                submit.Header.SequenceNumber,
                submit.Header.DeviceId,
                submit.Header.Direction,
                submit.Header.Endpoint,
                submit.TransferBufferLength,
                submit.StartFrame));

            if (!queued)
            {
                // A real client keeps one interrupt IN in flight; more than MaxPending means it is not one. Stall
                // instead of queueing, so the table cannot grow without limit.
                await SendSubmitReplyAsync(stream, sendLock, submit, UsbIpProtocol.StatusPipe, [], token)
                    .ConfigureAwait(false);
                return;
            }

            pendingSignal.Release();
            return;
        }

        // Any other endpoint is stalled rather than left hanging, so the client stops waiting.
        await SendSubmitReplyAsync(stream, sendLock, submit, UsbIpProtocol.StatusPipe, [], token)
            .ConfigureAwait(false);
    }

    private async Task HandleUnlinkAsync(
        NetworkStream stream, byte[] message, UrbTracker tracker, SemaphoreSlim sendLock, CancellationToken token)
    {
        var unlink = UsbIpUnlinkHeader.Parse(message);

        // A live pending URB is cancelled and will never be completed; anything else was already
        // completed or already cancelled, which the client learns from ECONNRESET.
        var status = tracker.TryCancel(unlink.UnlinkSequenceNumber)
            ? UsbIpProtocol.StatusOk
            : UsbIpProtocol.StatusConnectionReset;

        var reply = new byte[UsbIpRetUnlinkHeader.Size];
        new UsbIpRetUnlinkHeader(
            unlink.Header with { Command = UsbIpProtocol.CommandRetUnlink }, status).Write(reply);

        await SendAsync(stream, sendLock, reply, token).ConfigureAwait(false);
        Interlocked.Increment(ref _unlinksHandled);
    }

    private async Task CompletionLoopAsync(
        NetworkStream stream,
        UrbTracker tracker,
        SemaphoreSlim pendingSignal,
        SemaphoreSlim sendLock,
        CancellationTokenSource connection)
    {
        var token = connection.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!tracker.TryPeekOldest(out _))
                {
                    await pendingSignal.WaitAsync(token).ConfigureAwait(false);
                    continue;
                }

                var report = await State.WaitForReportAsync(token).ConfigureAwait(false);

                // The URB may have been cancelled while this report was being waited for; the
                // sample is dropped then, exactly as a tablet that nobody polled would drop it.
                if (!tracker.TryTakeOldest(out var urb))
                    continue;

                var reply = BuildSubmitReply(urb.ToHeader(UsbIpProtocol.CommandRetSubmit), 0, urb.StartFrame,
                    report, urb.BufferLength);

                await SendAsync(stream, sendLock, reply, token).ConfigureAwait(false);
                Interlocked.Increment(ref _submitsCompleted);
                Interlocked.Increment(ref _reportsSent);
            }
        }
        catch (Exception)
        {
            // The stream failed or the connection is closing; the reader stops with it.
            connection.Cancel();
        }
    }

    /// <summary>
    /// Turns one control request into a status and a data payload. Descriptor requests are cut to
    /// the requested length, and unknown requests are answered with zeroes instead of a stall so a
    /// driver probing for optional descriptors during enumeration still gets an answer.
    /// </summary>
    private (int Status, byte[] Data) ExecuteControlTransfer(UsbIpSubmitHeader submit)
    {
        var setup = submit.Setup;
        var requested = (int)setup.Length;
        var result = ExecuteControlTransferCore(submit, setup, requested);
        Trace?.Invoke($"control ep=0 dir={(setup.RequestType >> 7 & 1)} type=0x{setup.RequestType:X2} "
            + $"req=0x{setup.Request:X2} value=0x{setup.Value:X4} index=0x{setup.Index:X4} len={requested} "
            + $"=> status={result.Status} data={Math.Min(result.Data.Length, requested)}");
        return result;
    }

    /// <summary>
    /// Optional sink for a one-line summary of every control transfer. Diagnostics turn it on; the
    /// product leaves it null so the input path never formats strings.
    /// </summary>
    public static Action<string>? Trace { get; set; }

    private (int Status, byte[] Data) ExecuteControlTransferCore(
        UsbIpSubmitHeader submit, UsbSetupPacket setup, int requested)
    {

        switch (setup.RequestType, setup.Request)
        {
            // The writes this device accepts and only acknowledges: it has no output or feature
            // reports, so nothing is stored, but the client must not see a stall.
            case (StandardHostToDevice, StandardSetConfiguration):
            case (StandardHostToDevice, StandardSetInterface):
            case (StandardHostToDevice, StandardClearFeature):
            case (StandardHostToDevice, StandardSetFeature):
            case (HidHostToDevice, HidSetIdle):
            case (HidHostToDevice, HidSetReport):
            case (HidHostToDevice, HidSetProtocol):
                return (UsbIpProtocol.StatusOk, []);

            case (StandardDeviceToHost, StandardGetDescriptor):
                return Answer(DeviceDescriptor(setup), requested);

            case (StandardInterfaceToHost, StandardGetDescriptor):
                return Answer(InterfaceDescriptor(setup), requested);

            // GET_STATUS is the request code 0x00 of every standard recipient, so it is answered
            // with the required two zero bytes for a device, an interface and an endpoint alike.
            case (StandardDeviceToHost or StandardInterfaceToHost or StandardEndpointToHost, StandardGetStatus):
                return Answer([0x00, 0x00], requested);

            case (StandardDeviceToHost or StandardEndpointToHost, StandardGetConfiguration):
                return Answer([TabletDescriptors.ConfigurationValue], requested);

            case (StandardInterfaceToHost or StandardEndpointToHost, StandardGetInterface):
                return Answer([TabletDescriptors.InterfaceNumber], requested);

            case (HidInterfaceToHost, HidGetReport):
                return (UsbIpProtocol.StatusOk, PadOrTruncate(State.CurrentReport, requested));

            case (HidInterfaceToHost, HidGetProtocol):
                return Answer([ReportProtocol], requested);

            default:
                // Any other host-to-device request is acknowledged, and any other device-to-host
                // request is answered with zeroes instead of a stall.
                return (UsbIpProtocol.StatusOk, (setup.RequestType & DeviceToHostBit) == 0
                    ? []
                    : new byte[Math.Min(requested, 8)]);
        }
    }

    /// <summary>
    /// Answers with a known descriptor cut to the requested length, or with the eight zero bytes an
    /// unknown descriptor request gets so enumeration survives it.
    /// </summary>
    private static (int Status, byte[] Data) Answer(byte[]? data, int requested)
    {
        if (data is null)
            return (UsbIpProtocol.StatusOk, new byte[Math.Min(requested, 8)]);

        return (UsbIpProtocol.StatusOk, requested >= data.Length ? data : data[..requested]);
    }

    private static byte[]? DeviceDescriptor(UsbSetupPacket setup) => (byte)(setup.Value >> 8) switch
    {
        TabletDescriptors.DescriptorTypeDevice => [.. TabletDescriptors.DeviceDescriptor],
        TabletDescriptors.DescriptorTypeConfiguration => [.. TabletDescriptors.ConfigurationDescriptor],
        TabletDescriptors.DescriptorTypeString => StringDescriptor((byte)setup.Value),
        TabletDescriptors.DescriptorTypeHidReport => [.. TabletDescriptors.ReportDescriptor],
        _ => null
    };

    private static byte[]? InterfaceDescriptor(UsbSetupPacket setup) => setup.Value switch
    {
        DescriptorIndexHid => [.. TabletDescriptors.HidDescriptor],
        DescriptorIndexReport => [.. TabletDescriptors.ReportDescriptor],
        _ => null
    };

    private static byte[]? StringDescriptor(byte index)
    {
        var descriptor = TabletDescriptors.GetStringDescriptor(index);
        return descriptor.IsDefaultOrEmpty ? null : [.. descriptor];
    }

    /// <summary>Copies a report into exactly the requested length, padding or truncating it.</summary>
    private static byte[] PadOrTruncate(ReadOnlySpan<byte> data, int requested)
    {
        var length = Math.Min(requested, MaxControlDataLength);
        var buffer = new byte[length];
        data[..Math.Min(data.Length, length)].CopyTo(buffer);
        return buffer;
    }

    private async Task SendSubmitReplyAsync(
        NetworkStream stream,
        SemaphoreSlim sendLock,
        UsbIpSubmitHeader submit,
        int status,
        byte[] data,
        CancellationToken token)
    {
        var reply = BuildSubmitReply(
            submit.Header with { Command = UsbIpProtocol.CommandRetSubmit },
            status,
            submit.StartFrame,
            data,
            submit.TransferBufferLength);

        await SendAsync(stream, sendLock, reply, token).ConfigureAwait(false);
        Interlocked.Increment(ref _submitsCompleted);
    }

    private static byte[] BuildSubmitReply(
        UsbIpUrbHeader header, int status, int startFrame, ReadOnlySpan<byte> data, int bufferLength)
    {
        var length = Math.Clamp(data.Length, 0, Math.Max(0, bufferLength));
        var reply = new byte[UsbIpRetSubmitHeader.Size + length];
        new UsbIpRetSubmitHeader(header, status, length, startFrame, 0, 0).Write(reply);
        data[..length].CopyTo(reply.AsSpan(UsbIpRetSubmitHeader.Size));
        return reply;
    }

    private static byte[] BuildDevListReply()
    {
        var reply = new byte[UsbIpOpHeader.Size + sizeof(uint) + UsbIpDeviceInfo.Size];
        UsbIpOpHeader.Create(UsbIpProtocol.OpReplyDevList).Write(reply);
        UsbIpProtocol.WriteUInt32(reply.AsSpan(UsbIpOpHeader.Size), 1);
        UsbIpDeviceInfo.Tablet.Write(reply.AsSpan(UsbIpOpHeader.Size + sizeof(uint)));
        return reply;
    }

    private static byte[] BuildImportReply()
    {
        var reply = new byte[UsbIpOpHeader.Size + UsbIpDeviceInfo.Size];
        UsbIpOpHeader.Create(UsbIpProtocol.OpReplyImport).Write(reply);
        UsbIpDeviceInfo.Tablet.Write(reply.AsSpan(UsbIpOpHeader.Size));
        return reply;
    }

    private static byte[] BuildOpReply(ushort command, uint status)
    {
        var reply = new byte[UsbIpOpHeader.Size];
        UsbIpOpHeader.Create(command, status).Write(reply);
        return reply;
    }

    /// <summary>Writes one reply, serialised with every other writer of this connection.</summary>
    private static async Task SendAsync(
        NetworkStream stream, SemaphoreSlim sendLock, ReadOnlyMemory<byte> data, CancellationToken token)
    {
        await sendLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(data, token).ConfigureAwait(false);
        }
        finally
        {
            sendLock.Release();
        }
    }

    private static async Task ReadExactlyAsync(Stream stream, Memory<byte> buffer, CancellationToken token)
    {
        try
        {
            await stream.ReadExactlyAsync(buffer, token).ConfigureAwait(false);
        }
        catch (EndOfStreamException)
        {
            // A client that disappears mid-message is a disconnect, not a failure of the server.
            throw new InvalidDataException("The USB/IP client closed the connection mid-message.");
        }
    }

    private static async Task DrainAsync(Stream stream, int length, CancellationToken token)
    {
        var buffer = new byte[Math.Min(length, MaxControlDataLength)];
        var remaining = length;
        while (remaining > 0)
        {
            var chunk = Math.Min(remaining, buffer.Length);
            await stream.ReadExactlyAsync(buffer.AsMemory(0, chunk), token).ConfigureAwait(false);
            remaining -= chunk;
        }
    }
}
