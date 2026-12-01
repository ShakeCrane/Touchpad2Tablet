using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Drives a live <see cref="UsbIpServer"/> over loopback TCP with exactly the messages a USB/IP
/// client driver sends: devlist, import, every descriptor request Windows needs while enumerating,
/// then interrupt IN reports and an unlink. Proves the whole wire format without installing a
/// driver, without admin rights and without touching a real device.
/// </summary>
internal static class UsbIpSelfTestProbe
{
    private const byte GetDescriptor = 0x06;
    private const byte SetConfiguration = 0x09;

    private static int _checks;
    private static int _failures;

    public static int Run()
    {
        var state = new VirtualTabletState();
        var server = new UsbIpServer(0, state);
        server.Start();
        Console.WriteLine($"usbip: listening on 127.0.0.1:{server.Port}");

        try
        {
            RunWireChecks(server, state);
        }
        catch (Exception ex)
        {
            Check("unexpected error", false, $"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            server.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }

        Console.WriteLine(_failures == 0 ? $"PASS: {_checks} checks" : $"FAIL: {_failures} check(s)");
        return _failures == 0 ? 0 : 1;
    }

    private static void RunWireChecks(UsbIpServer server, VirtualTabletState state)
    {
        UsbIpDeviceInfo listed;
        using (var client = new UsbIpProbeClient(server.Port))
        {
            listed = CheckDevList(client);
            CheckImport(client, listed);
            CheckDeviceDescriptor(client);
            var configuration = CheckConfigurationDescriptor(client);
            CheckSetConfiguration(client);
            CheckHidRequests(client, state);
            CheckReportDescriptor(client, configuration);
            CheckInterruptReport(client, state);
            CheckReportOrdering(client, state);
            CheckUnlink(client);
            CheckStalledEndpoint(client);
        }

        // Malformed input must cost the offending client its connection and nothing else.
        using (var client = new UsbIpProbeClient(server.Port))
        {
            client.WriteRaw(BuildMalformedMessage());
        }

        // A second client proves the listener survived the first one's disconnect.
        using (var client = new UsbIpProbeClient(server.Port))
        {
            var (count, device) = client.RequestDevList();
            Check(
                "devlist after reconnect",
                count == 1 && device == listed,
                $"devices={count} busid=\"{device.BusId}\" vid=0x{device.VendorId:X4} pid=0x{device.ProductId:X4}");
        }

        Check(
            "server counters",
            server.DevicesEnumerated >= 2 && server.UnlinksHandled == 1 && server.ReportsSent == 3,
            $"devices={server.DevicesEnumerated} submits={server.SubmitsCompleted} "
            + $"unlinks={server.UnlinksHandled} reports={server.ReportsSent}");
    }

    private static UsbIpDeviceInfo CheckDevList(UsbIpProbeClient client)
    {
        var (count, device) = client.RequestDevList();
        Check("OP_REQ_DEVLIST device count", count == 1, $"ndev={count}");
        Check(
            "OP_REQ_DEVLIST identity",
            device.VendorId == TabletDescriptors.VendorId
            && device.ProductId == TabletDescriptors.ProductId
            && device.BusId == UsbIpProtocol.BusId
            && device.BusNum == UsbIpProtocol.BusNum
            && device.DevNum == UsbIpProtocol.DevNum
            && device.Speed == UsbIpProtocol.SpeedFull,
            $"busid=\"{device.BusId}\" busnum={device.BusNum} devnum={device.DevNum} speed={device.Speed} "
            + $"vid=0x{device.VendorId:X4} pid=0x{device.ProductId:X4}");
        return device;
    }

    private static void CheckImport(UsbIpProbeClient client, UsbIpDeviceInfo listed)
    {
        var (status, imported) = client.RequestImport(UsbIpProtocol.BusId);
        Check("OP_REQ_IMPORT status", status == UsbIpProtocol.StatusOk, $"status={status}");
        Check(
            "OP_REQ_IMPORT device struct",
            imported == listed,
            $"busid=\"{imported.BusId}\" busnum={imported.BusNum} devnum={imported.DevNum} "
            + $"vid=0x{imported.VendorId:X4} pid=0x{imported.ProductId:X4} path=\"{imported.Path}\"");
    }

    private static void CheckDeviceDescriptor(UsbIpProbeClient client)
    {
        var device = client.ControlIn(0x80, GetDescriptor, 0x0100, 0, 18);
        Check("GET_DESCRIPTOR device status", device.Status == 0, $"status={device.Status}");
        Check(
            "GET_DESCRIPTOR device bytes",
            device.Data.AsSpan().SequenceEqual(TabletDescriptors.DeviceDescriptor.AsSpan()),
            $"len={device.Data.Length} bytes={Convert.ToHexString(device.Data)}");
    }

    private static byte[] CheckConfigurationDescriptor(UsbIpProbeClient client)
    {
        var configuration = client.ControlIn(0x80, GetDescriptor, 0x0200, 0, 255);
        var data = configuration.Data;
        Check(
            "GET_DESCRIPTOR configuration length",
            data.Length == TabletDescriptors.ConfigurationDescriptor.Length,
            $"len={data.Length} expected={TabletDescriptors.ConfigurationDescriptor.Length}");
        Check(
            "GET_DESCRIPTOR configuration bytes",
            data.AsSpan().SequenceEqual(TabletDescriptors.ConfigurationDescriptor.AsSpan()),
            $"bytes={Convert.ToHexString(data)}");
        Check(
            "configuration declares a HID interface",
            At(data, 14) == TabletDescriptors.InterfaceClassHid && At(data, 13) == 1,
            $"bInterfaceClass={At(data, 14)} bNumEndpoints={At(data, 13)}");
        Check(
            "configuration declares interrupt IN 0x81 / 64 bytes",
            At(data, 29) == TabletDescriptors.InterruptInEndpoint
            && data.Length >= 33
            && BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(31)) == TabletDescriptors.InterruptInMaxPacketSize,
            $"bEndpointAddress=0x{At(data, 29):X2} wMaxPacketSize="
            + $"{(data.Length >= 33 ? BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(31)) : -1)}");
        return data;
    }

    private static void CheckSetConfiguration(UsbIpProbeClient client)
    {
        var reply = client.ControlOut(0x00, SetConfiguration, 1, 0, payload: null);
        Check(
            "SET_CONFIGURATION(1)",
            reply.Status == 0 && reply.Data.Length == 0,
            $"status={reply.Status} actual_length={reply.Data.Length}");
    }

    private static void CheckHidRequests(UsbIpProbeClient client, VirtualTabletState state)
    {
        var hid = client.ControlIn(0x81, GetDescriptor, 0x2100, 0, 9);
        Check(
            "GET_DESCRIPTOR HID",
            hid.Status == 0 && hid.Data.AsSpan().SequenceEqual(TabletDescriptors.HidDescriptor.AsSpan()),
            $"len={hid.Data.Length} bytes={Convert.ToHexString(hid.Data)}");

        var setIdle = client.ControlOut(0x21, 0x0A, 0, 0, payload: null);
        Check("HID SET_IDLE", setIdle.Status == 0, $"status={setIdle.Status}");

        var setProtocol = client.ControlOut(0x21, 0x0B, 1, 0, payload: null);
        Check("HID SET_PROTOCOL", setProtocol.Status == 0, $"status={setProtocol.Status}");

        var getProtocol = client.ControlIn(0xA1, 0x03, 0, 0, 1);
        Check(
            "HID GET_PROTOCOL",
            getProtocol.Status == 0 && getProtocol.Data.Length == 1 && getProtocol.Data[0] == 1,
            $"status={getProtocol.Status} data={Convert.ToHexString(getProtocol.Data)}");

        // wValue 0x0100: input report, which carries no report id (the feature report owns id 2).
        var getReport = client.ControlIn(0xA1, 0x01, 0x0100, 0, TabletPenReport.Length);
        Check(
            "HID GET_REPORT mirrors the current report",
            getReport.Status == 0 && getReport.Data.AsSpan().SequenceEqual(state.CurrentReport),
            $"status={getReport.Status} data={Convert.ToHexString(getReport.Data)}");
    }

    private static void CheckReportDescriptor(UsbIpProbeClient client, byte[] configuration)
    {
        var declared = configuration.Length >= 27
            ? (int)BinaryPrimitives.ReadUInt16LittleEndian(configuration.AsSpan(25))
            : -1;

        var report = client.ControlIn(0x81, GetDescriptor, 0x2200, 0, 255);
        Check(
            "GET_DESCRIPTOR HID report bytes",
            report.Status == 0 && report.Data.AsSpan().SequenceEqual(TabletDescriptors.ReportDescriptor.AsSpan()),
            $"len={report.Data.Length} bytes={Convert.ToHexString(report.Data)}");
        Check(
            "report descriptor length matches the HID descriptor",
            declared == report.Data.Length && declared == TabletDescriptors.ReportDescriptor.Length,
            $"declared={declared} received={report.Data.Length} expected={TabletDescriptors.ReportDescriptor.Length}");

        var truncated = client.ControlIn(0x81, GetDescriptor, 0x2200, 0, 64);
        Check(
            "GET_DESCRIPTOR honours a short wLength",
            truncated.Data.Length == 64
            && truncated.Data.AsSpan().SequenceEqual(TabletDescriptors.ReportDescriptor.AsSpan(0, 64)),
            $"len={truncated.Data.Length} (wLength=64)");
    }

    private static void CheckInterruptReport(UsbIpProbeClient client, VirtualTabletState state)
    {
        var submitted = client.SubmitInterruptIn(64);
        state.Publish(
            TabletPenReport.MaxX, TabletPenReport.MaxY, tipDown: true, pressure: TabletPenReport.MaxPressure);
        var expected = TabletPenReport.Build(
            TabletPenReport.MaxX, TabletPenReport.MaxY, tipDown: true, pressure: TabletPenReport.MaxPressure);

        var reply = client.ReadSubmit();
        Check(
            "interrupt IN completion",
            reply.Sequence == submitted && reply.Status == 0,
            $"seqnum={reply.Sequence} status={reply.Status}");
        Check("interrupt IN actual_length", reply.Data.Length == TabletPenReport.Length, $"actual_length={reply.Data.Length}");
        Check(
            "interrupt IN payload",
            reply.Data.AsSpan().SequenceEqual(expected),
            $"bytes={Convert.ToHexString(reply.Data)}");
    }

    private static void CheckReportOrdering(UsbIpProbeClient client, VirtualTabletState state)
    {
        var first = client.SubmitInterruptIn(64);
        var second = client.SubmitInterruptIn(64);

        var reportA = TabletPenReport.Build(100, 200, tipDown: true, pressure: 10);
        var reportB = TabletPenReport.Build(300, 400, tipDown: true, pressure: 20);
        state.PublishReport(reportA);
        state.PublishReport(reportB);

        var replyOne = client.ReadSubmit();
        var replyTwo = client.ReadSubmit();
        Check(
            "two URBs complete in submission order",
            replyOne.Sequence == first && replyTwo.Sequence == second,
            $"seqnums={replyOne.Sequence},{replyTwo.Sequence} expected={first},{second}");
        Check(
            "two reports arrive in publish order",
            replyOne.Data.AsSpan().SequenceEqual(reportA) && replyTwo.Data.AsSpan().SequenceEqual(reportB),
            $"{Convert.ToHexString(replyOne.Data)} then {Convert.ToHexString(replyTwo.Data)}");
    }

    private static void CheckUnlink(UsbIpProbeClient client)
    {
        var pending = client.SubmitInterruptIn(64);
        var reply = client.Unlink(pending);
        Check("USBIP_CMD_UNLINK status", reply.Status == 0, $"status={reply.Status}");

        var completed = client.ReadsAnyWithin(TimeSpan.FromMilliseconds(200));
        Check(
            "cancelled URB is never completed",
            !completed,
            completed ? "a RET_SUBMIT arrived after the unlink" : "no RET_SUBMIT within 200 ms");
    }

    private static void CheckStalledEndpoint(UsbIpProbeClient client)
    {
        // Endpoint 3 is not the tablet's interrupt IN endpoint, so it must be stalled instead of
        // left waiting for a report that will never come.
        var submitted = client.SubmitInterruptIn(64, endpoint: 3);
        var reply = client.ReadSubmit();
        Check(
            "unsupported endpoint is stalled",
            reply.Sequence == submitted && reply.Status == UsbIpProtocol.StatusPipe && reply.Data.Length == 0,
            $"status={reply.Status} actual_length={reply.Data.Length}");
    }

    /// <summary>A submit whose command is unknown: the server has to drop this connection only.</summary>
    private static byte[] BuildMalformedMessage()
    {
        var message = new byte[UsbIpSubmitHeader.Size];
        UsbIpProtocol.WriteUInt32(message, 0xDEADBEEF);
        return message;
    }

    private static int At(byte[] data, int index) => index >= 0 && index < data.Length ? data[index] : -1;    private static void Check(string name, bool passed, string measured)
    {
        _checks++;
        if (passed)
        {
            Console.WriteLine($"PASS  {name}: {measured}");
            return;
        }

        _failures++;
        Console.WriteLine($"FAIL  {name}: {measured}");
    }

    /// <summary>
    /// A USB/IP client that sends exactly what a client driver sends: operation headers, control
    /// URBs, interrupt IN URBs and unlinks, read back in order with a timeout so a missing reply
    /// fails the check instead of hanging the probe.
    /// </summary>
    private sealed class UsbIpProbeClient : IDisposable
    {
        private const int TimeoutMilliseconds = 2000;
        private const uint DeviceId = (UsbIpProtocol.BusNum << 16) | UsbIpProtocol.DevNum;

        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private uint _sequence;

        public UsbIpProbeClient(int port)
        {
            _tcp = new TcpClient { NoDelay = true };
            _tcp.Connect(IPAddress.Loopback, port);
            _stream = _tcp.GetStream();
            _stream.ReadTimeout = TimeoutMilliseconds;
            _stream.WriteTimeout = TimeoutMilliseconds;
        }

        public void Dispose()
        {
            _stream.Dispose();
            _tcp.Dispose();
        }

        public (uint DeviceCount, UsbIpDeviceInfo Device) RequestDevList()
        {
            WriteOperation(UsbIpProtocol.OpRequestDevList);

            var header = ReadOperationHeader();
            Expect(header.Command == UsbIpProtocol.OpReplyDevList, $"expected OP_REP_DEVLIST, got 0x{header.Command:X4}");

            var count = UsbIpProtocol.ReadUInt32(Read(4));
            return (count, UsbIpDeviceInfo.Parse(Read(UsbIpDeviceInfo.Size)));
        }

        public (uint Status, UsbIpDeviceInfo Device) RequestImport(string busId)
        {
            WriteOperation(UsbIpProtocol.OpRequestImport);
            var name = new byte[UsbIpDeviceInfo.BusIdLength];
            UsbIpProtocol.WriteFixedAscii(name, busId);
            _stream.Write(name);

            var header = ReadOperationHeader();
            Expect(header.Command == UsbIpProtocol.OpReplyImport, $"expected OP_REP_IMPORT, got 0x{header.Command:X4}");
            return header.Status != UsbIpProtocol.StatusOk
                ? (header.Status, default)
                : (header.Status, UsbIpDeviceInfo.Parse(Read(UsbIpDeviceInfo.Size)));
        }

        public (int Status, byte[] Data) ControlIn(
            byte requestType, byte request, ushort value, ushort index, ushort length)
        {
            var sequence = NextSequence();
            var message = new byte[UsbIpSubmitHeader.Size];
            new UsbIpSubmitHeader(
                new UsbIpUrbHeader(
                    UsbIpProtocol.CommandSubmit, sequence, DeviceId, UsbIpProtocol.DirectionIn, 0),
                0,
                length,
                0,
                0,
                0,
                new UsbSetupPacket(requestType, request, value, index, length)).Write(message);
            _stream.Write(message);

            return Complete(sequence);
        }

        public (int Status, byte[] Data) ControlOut(
            byte requestType, byte request, ushort value, ushort index, byte[]? payload)
        {
            var sequence = NextSequence();
            var length = payload?.Length ?? 0;
            var message = new byte[UsbIpSubmitHeader.Size + length];
            new UsbIpSubmitHeader(
                new UsbIpUrbHeader(
                    UsbIpProtocol.CommandSubmit, sequence, DeviceId, UsbIpProtocol.DirectionOut, 0),
                0,
                length,
                0,
                0,
                0,
                new UsbSetupPacket(requestType, request, value, index, (ushort)length)).Write(message);
            payload?.CopyTo(message, UsbIpSubmitHeader.Size);
            _stream.Write(message);

            return Complete(sequence);
        }

        public uint SubmitInterruptIn(int bufferLength, uint endpoint = UsbIpProtocol.InterruptEndpointNumber)
        {
            var sequence = NextSequence();
            var message = new byte[UsbIpSubmitHeader.Size];
            new UsbIpSubmitHeader(
                new UsbIpUrbHeader(
                    UsbIpProtocol.CommandSubmit,
                    sequence,
                    DeviceId,
                    UsbIpProtocol.DirectionIn,
                    endpoint),
                0,
                bufferLength,
                0,
                0,
                0,
                default).Write(message);
            _stream.Write(message);
            return sequence;
        }

        /// <summary>Sends bytes the protocol never defines, to prove the server survives them.</summary>
        public void WriteRaw(byte[] payload) => _stream.Write(payload);

        public (uint Sequence, int Status, byte[] Data) ReadSubmit()
        {
            var header = Read(UsbIpRetSubmitHeader.Size);
            var basic = UsbIpUrbHeader.Parse(header);
            Expect(
                basic.Command == UsbIpProtocol.CommandRetSubmit,
                $"expected USBIP_RET_SUBMIT, got 0x{basic.Command:X8}");

            var status = UsbIpProtocol.ReadInt32(header.AsSpan(20));
            var actualLength = UsbIpProtocol.ReadInt32(header.AsSpan(24));
            var data = actualLength > 0 ? Read(actualLength) : [];
            return (basic.SequenceNumber, status, data);
        }

        public (uint Sequence, int Status) Unlink(uint targetSequence)
        {
            var sequence = NextSequence();
            var message = new byte[UsbIpUnlinkHeader.Size];
            new UsbIpUnlinkHeader(
                new UsbIpUrbHeader(
                    UsbIpProtocol.CommandUnlink, sequence, DeviceId, UsbIpProtocol.DirectionOut, 0),
                targetSequence).Write(message);
            _stream.Write(message);

            var header = Read(UsbIpRetUnlinkHeader.Size);
            var basic = UsbIpUrbHeader.Parse(header);
            Expect(
                basic.Command == UsbIpProtocol.CommandRetUnlink,
                $"expected USBIP_RET_UNLINK, got 0x{basic.Command:X8}");
            Expect(basic.SequenceNumber == sequence, $"expected unlink completion {sequence}, got {basic.SequenceNumber}");

            return (basic.SequenceNumber, UsbIpProtocol.ReadInt32(header.AsSpan(20)));
        }

        /// <summary>Waits the given time for any bytes at all, which is how a stray reply shows up.</summary>
        public bool ReadsAnyWithin(TimeSpan timeout)
        {
            _stream.ReadTimeout = (int)timeout.TotalMilliseconds;
            try
            {
                var buffer = new byte[UsbIpRetSubmitHeader.Size];
                return _stream.Read(buffer, 0, buffer.Length) > 0;
            }
            catch (IOException)
            {
                return false;
            }
            finally
            {
                _stream.ReadTimeout = TimeoutMilliseconds;
            }
        }

        private (int Status, byte[] Data) Complete(uint sequence)
        {
            var reply = ReadSubmit();
            Expect(reply.Sequence == sequence, $"expected completion of seqnum {sequence}, got {reply.Sequence}");
            return (reply.Status, reply.Data);
        }

        private void WriteOperation(ushort command)
        {
            var buffer = new byte[UsbIpOpHeader.Size];
            UsbIpOpHeader.Create(command).Write(buffer);
            _stream.Write(buffer);
        }

        private UsbIpOpHeader ReadOperationHeader()
        {
            var header = UsbIpOpHeader.Parse(Read(UsbIpOpHeader.Size));
            Expect(
                header.Version == UsbIpProtocol.Version,
                $"expected USB/IP version 0x{UsbIpProtocol.Version:X4}, got 0x{header.Version:X4}");
            return header;
        }

        private uint NextSequence() => ++_sequence;

        private byte[] Read(int count)
        {
            var buffer = new byte[count];
            var offset = 0;
            while (offset < count)
            {
                var read = _stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                    throw new InvalidOperationException($"The server closed the connection after {offset} of {count} bytes.");

                offset += read;
            }

            return buffer;
        }

        private static void Expect(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
