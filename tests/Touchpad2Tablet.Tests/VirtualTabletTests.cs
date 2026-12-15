using System.Net;
using System.Net.Sockets;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class TabletPenReportTests
{
    [Fact]
    public void MaximalReportMatchesGoldenBytes()
    {
        // Tool marker 0x02, X 10000, Y 6000, status 0x05 (in range + tip), pressure 1023.
        var report = TabletPenReport.Build(10000, 6000, tipDown: true, pressure: 1023);
        Assert.Equal(8, report.Length);
        Assert.Equal("021027701705FF03", Convert.ToHexString(report));
    }

    [Fact]
    public void IdleReportKeepsOnlyInRange()
    {
        // No tip and no pressure, but still in range so the host keeps tracking the pen.
        var report = TabletPenReport.Build(0, 0, tipDown: false, pressure: 0);
        Assert.Equal("0200000000010000", Convert.ToHexString(report));
    }

    [Fact]
    public void OutOfRangeClearsTheStatusByte()
    {
        var report = TabletPenReport.Build(0, 0, tipDown: false, pressure: 0, inRange: false);
        Assert.Equal("0200000000000000", Convert.ToHexString(report));
    }

    [Fact]
    public void PressureIsClampedToTheTenBitField()
    {
        var report = TabletPenReport.Build(0, 0, tipDown: true, pressure: 4000);
        Assert.Equal(0xFF, report[6]);
        Assert.Equal(0x03, report[7]);
    }

    [Fact]
    public void AReleasedTipNeverReportsPressure()
    {
        // Applications must never see pressure without contact: the parser gates it on the tip bit.
        var report = TabletPenReport.Build(0, 0, tipDown: false, pressure: 500);
        Assert.Equal(0, report[6]);
        Assert.Equal(0, report[7]);
    }

    [Fact]
    public void CoordinatesUseLittleEndianByteOrder()
    {
        var report = TabletPenReport.Build(0x1234, 0x0ABC, tipDown: true, pressure: 0x0102);
        Assert.Equal(0x34, report[1]);
        Assert.Equal(0x12, report[2]);
        Assert.Equal(0xBC, report[3]);
        Assert.Equal(0x0A, report[4]);
        Assert.Equal(0x02, report[6]);
        Assert.Equal(0x01, report[7]);
    }

    [Fact]
    public void CoordinatesAreClampedToTheDeviceRange()
    {
        var report = TabletPenReport.Build(0xFFFF, 0xFFFF, tipDown: false, pressure: 0);
        Assert.Equal(TabletPenReport.MaxX, (ushort)(report[1] | (report[2] << 8)));
        Assert.Equal(TabletPenReport.MaxY, (ushort)(report[3] | (report[4] << 8)));
    }
}

public class TabletDescriptorTests
{
    [Fact]
    public void DeviceDescriptorIsTheWaltopIdentity()
    {
        Assert.Equal("12010002000000402F173200000101020301", Convert.ToHexString(TabletDescriptors.DeviceDescriptor.AsSpan()));
        Assert.Equal(18, TabletDescriptors.DeviceDescriptor.Length);
        Assert.Equal(0x172F, TabletDescriptors.VendorId);
        Assert.Equal(0x0032, TabletDescriptors.ProductId);
    }

    [Fact]
    public void HidDescriptorDeclaresTheReportDescriptorLength()
    {
        var hid = TabletDescriptors.HidDescriptor;
        Assert.Equal(9, hid.Length);
        Assert.Equal(TabletDescriptors.DescriptorTypeHid, hid[1]);
        Assert.Equal(TabletDescriptors.DescriptorTypeHidReport, hid[6]);
        Assert.Equal(TabletDescriptors.ReportDescriptor.Length, hid[7] | (hid[8] << 8));
    }
    [Fact]
    public void ConfigurationInterfaceAndEndpointAreTheOnesTheServerAdvertises()
    {
        var descriptor = TabletDescriptors.ConfigurationDescriptor;
        Assert.Equal(1, descriptor[4]);                                  // bNumInterfaces
        Assert.Equal(TabletDescriptors.InterfaceClassHid, descriptor[14]); // bInterfaceClass
        Assert.Equal(TabletDescriptors.InterruptInEndpoint, descriptor[29]);
        Assert.Equal(0x03, descriptor[30]);                              // bmAttributes: interrupt
        Assert.Equal(TabletDescriptors.InterruptInMaxPacketSize, descriptor[31] | (descriptor[32] << 8));
        Assert.Equal(TabletDescriptors.InterruptInInterval, descriptor[33]);
    }

    [Fact]
    public void ReportDescriptorDeclaresTheEightBytePenReport()
    {
        var descriptor = TabletDescriptors.ReportDescriptor;
        var hex = Convert.ToHexString(descriptor.AsSpan());

        // Digitizer collection (0x0D/0x01, which is what makes Windows treat it as an external pen)
        // with report ID 2, then X, Y, status and 16-bit pressure: 8 bytes per report.
        Assert.StartsWith("050D0901A1018502050109301500261027751095018102", hex);

        // Logical maxima of the Waltop 5.8": 10000 wide, 6000 high, 1023 pressure levels.
        Assert.Contains("261027", hex);
        Assert.Contains("267017", hex);
        Assert.Contains("26FF03", hex);

        // The report ID is what makes the report exactly 8 bytes on the wire, and there is no
        // feature report because the configuration's initialisation writes may fail harmlessly.
        Assert.Contains("8502", hex);
        Assert.DoesNotContain("B1", hex);
        Assert.EndsWith("C0", hex);
    }

    [Fact]
    public void StringDescriptorsCarryTheirUtf16Text()
    {
        Assert.Equal("04030904", Convert.ToHexString(TabletDescriptors.LanguageDescriptor.AsSpan()));

        var product = TabletDescriptors.ProductString;
        Assert.Equal(product.Length, product[0]);
        Assert.Equal(TabletDescriptors.DescriptorTypeString, product[1]);
        Assert.Equal(
            "Touchpad2Tablet Virtual Tablet",
            System.Text.Encoding.Unicode.GetString(product.AsSpan(2..)));

        Assert.Equal("T2T-0001", System.Text.Encoding.Unicode.GetString(TabletDescriptors.SerialString.AsSpan(2..)));
        Assert.True(TabletDescriptors.GetStringDescriptor(4).IsEmpty);
    }
}

public class UsbIpDeviceStructTests
{
    [Fact]
    public void RoundTripsThroughTheThreeHundredAndTwelveByteStruct()
    {
        var buffer = new byte[UsbIpDeviceInfo.Size];
        UsbIpDeviceInfo.Tablet.Write(buffer);

        var parsed = UsbIpDeviceInfo.Parse(buffer);
        Assert.Equal(312, buffer.Length);
        Assert.Equal(UsbIpDeviceInfo.Tablet, parsed);
        Assert.Equal("1-1", parsed.BusId);
        Assert.Equal(1u, parsed.BusNum);
        Assert.Equal(2u, parsed.DevNum);
        Assert.Equal(2u, parsed.Speed);
    }

    [Fact]
    public void NumericFieldsUseNetworkByteOrder()
    {
        var buffer = new byte[UsbIpDeviceInfo.Size];
        UsbIpDeviceInfo.Tablet.Write(buffer);

        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x01 }, buffer[288..292]); // busnum
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x02 }, buffer[292..296]); // devnum
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x02 }, buffer[296..300]); // speed
        Assert.Equal(0x17, buffer[300]);                                       // idVendor high byte
        Assert.Equal(0x2F, buffer[301]);
        Assert.Equal(0x00, buffer[302]);                                       // idProduct
        Assert.Equal(0x32, buffer[303]);
        Assert.Equal(0x01, buffer[309]);                                       // bConfigurationValue
        Assert.Equal(0x01, buffer[310]);                                       // bNumConfigurations
        Assert.Equal(0x01, buffer[311]);                                       // bNumInterfaces
    }

    [Fact]
    public void StringFieldsAreAsciiAndZeroPadded()
    {
        var buffer = new byte[UsbIpDeviceInfo.Size];
        UsbIpDeviceInfo.Tablet.Write(buffer);

        Assert.Equal("1-1", System.Text.Encoding.ASCII.GetString(buffer, 256, 3));
        Assert.Equal(0, buffer[259]);
        Assert.Equal(0, buffer[20]);    // the short path is zero padded to its full width
        Assert.Equal(0, buffer[255]);
        Assert.Equal(0, buffer[287]);
    }
}

public class UsbIpProtocolTests
{
    [Fact]
    public void OperationHeaderIsBigEndian()
    {
        var buffer = new byte[UsbIpOpHeader.Size];
        UsbIpOpHeader.Create(UsbIpProtocol.OpRequestDevList).Write(buffer);

        Assert.Equal(new byte[] { 0x01, 0x11, 0x80, 0x05, 0x00, 0x00, 0x00, 0x00 }, buffer);

        var parsed = UsbIpOpHeader.Parse(buffer);
        Assert.Equal(UsbIpProtocol.Version, parsed.Version);
        Assert.Equal(UsbIpProtocol.OpRequestDevList, parsed.Command);
        Assert.Equal(0u, parsed.Status);
    }

    [Fact]
    public void SubmitHeaderRoundTripsItsTwentyEightFieldsPlusSetup()
    {
        var message = new byte[UsbIpSubmitHeader.Size];
        var header = new UsbIpSubmitHeader(
            new UsbIpUrbHeader(UsbIpProtocol.CommandSubmit, 7, 0x00010002, UsbIpProtocol.DirectionIn, 1),
            TransferFlags: 0,
            TransferBufferLength: 64,
            StartFrame: 0,
            PacketCount: 0,
            Interval: 1,
            new UsbSetupPacket(0xA1, 0x01, 0x0200, 0, 9));
        header.Write(message);

        Assert.Equal(48, message.Length);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x07 }, message[4..8]);     // seqnum, big endian
        Assert.Equal(new byte[] { 0x00, 0x01, 0x00, 0x02 }, message[8..12]);    // devid, big endian
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x40 }, message[24..28]);   // buffer length, big endian
        Assert.Equal(new byte[] { 0x00, 0x02 }, message[42..44]);               // wValue, little endian
        Assert.Equal(new byte[] { 0x09, 0x00 }, message[46..48]);               // wLength, little endian

        var parsed = UsbIpSubmitHeader.Parse(message);
        Assert.Equal(header, parsed);
        Assert.Equal((ushort)9, parsed.Setup.Length);
        Assert.Equal(UsbIpProtocol.InterruptEndpointNumber, parsed.Header.Endpoint);
    }

    [Fact]
    public void CompletionHeadersAreAllFortyEightBytes()
    {
        // The protocol document lists only the fields, but real implementations transmit the whole
        // 48-byte union struct and clients read a fixed 48 bytes; a 40-byte reply hangs them.
        Assert.Equal(48, UsbIpRetSubmitHeader.Size);
        Assert.Equal(48, UsbIpRetUnlinkHeader.Size);
        Assert.Equal(48, UsbIpUnlinkHeader.Size);

        var unlink = new byte[UsbIpUnlinkHeader.Size];
        new UsbIpUnlinkHeader(new UsbIpUrbHeader(UsbIpProtocol.CommandUnlink, 3, 1, 0, 0), 9).Write(unlink);
        Assert.Equal(new byte[] { 0x00, 0x00, 0x00, 0x09 }, unlink[20..24]);
        Assert.All(unlink[24..], b => Assert.Equal(0, b));
    }
}

public class UrbTrackerTests
{
    private static PendingUrb Urb(uint sequence) => new(sequence, 0x00010002, 1, 1, 64, 0);

    [Fact]
    public void PendingUrbsCompleteInSubmissionOrder()
    {
        var tracker = new UrbTracker();
        tracker.Add(Urb(1));
        tracker.Add(Urb(2));

        Assert.True(tracker.TryPeekOldest(out var peeked));
        Assert.Equal(1u, peeked.SequenceNumber);
        Assert.Equal(2, tracker.Count);

        Assert.True(tracker.TryTakeOldest(out var first));
        Assert.Equal(1u, first.SequenceNumber);
        Assert.True(tracker.TryTakeOldest(out var second));
        Assert.Equal(2u, second.SequenceNumber);
        Assert.False(tracker.TryTakeOldest(out _));
    }

    [Fact]
    public void UnlinkCancelsOnlyAPendingUrb()
    {
        var tracker = new UrbTracker();
        tracker.Add(Urb(7));

        Assert.True(tracker.TryCancel(7));
        Assert.Equal(0, tracker.Count);
        Assert.False(tracker.TryCancel(7));
        Assert.False(tracker.TryTakeOldest(out _));
    }

    [Fact]
    public void UnlinkAfterCompletionIsRejectedJustLikeAnUnknownSequence()
    {
        var tracker = new UrbTracker();
        tracker.Add(Urb(9));
        Assert.True(tracker.TryTakeOldest(out _));

        Assert.False(tracker.TryCancel(9));
        Assert.False(tracker.TryCancel(404));
    }

    [Fact]
    public void ClearDropsEveryPendingUrb()
    {
        var tracker = new UrbTracker();
        tracker.Add(Urb(1));
        tracker.Add(Urb(2));

        tracker.Clear();

        Assert.Equal(0, tracker.Count);
        Assert.False(tracker.TryCancel(1));
    }
}

public class VirtualTabletStateTests
{
    [Fact]
    public void UnpublishedStateReportsAPenOutOfProximity()
    {
        var state = new VirtualTabletState();
        Assert.Equal(0, state.Version);
        Assert.Equal(TabletPenReport.Build(0, 0, false, 0, inRange: false), state.CurrentReport);
    }

    [Fact]
    public async Task PublishWakesTheWaitingTransfer()
    {
        var state = new VirtualTabletState();
        var waiting = state.WaitForReportAsync(CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        state.Publish(10208, 7424, tipDown: true, pressure: 511);

        Assert.Equal(TabletPenReport.Build(10208, 7424, true, 511), await waiting);
        Assert.Equal(1, state.Version);
    }

    [Fact]
    public async Task BurstIsDeliveredInPublishOrder()
    {
        var state = new VirtualTabletState();
        var first = TabletPenReport.Build(1, 1, true, 1);
        var second = TabletPenReport.Build(2, 2, true, 2);

        state.PublishReport(first);
        state.PublishReport(second);

        Assert.Equal(first, await state.WaitForReportAsync(CancellationToken.None));
        Assert.Equal(second, await state.WaitForReportAsync(CancellationToken.None));
        Assert.Equal(2, state.Version);
        Assert.Equal(second, state.CurrentReport);
    }

    [Fact]
    public async Task OldSamplesAreDroppedOnceNobodyHasReadThem()
    {
        var state = new VirtualTabletState();
        var published = VirtualTabletState.MaxPendingReports + 4;
        for (var i = 0; i < published; i++)
            state.Publish((ushort)i, 0, tipDown: true, pressure: 0);

        var reports = new List<byte[]>();
        for (var i = 0; i < VirtualTabletState.MaxPendingReports; i++)
            reports.Add(await state.WaitForReportAsync(CancellationToken.None));

        // The newest sample always survives and the dropped ones are the oldest.
        Assert.Equal(TabletPenReport.Build((ushort)(published - 1), 0, true, 0), reports[^1]);
        Assert.Equal(TabletPenReport.Build(4, 0, true, 0), reports[0]);
    }

    [Fact]
    public async Task WaitingEndsWhenTheConnectionIsCancelled()
    {
        var state = new VirtualTabletState();
        using var cancellation = new CancellationTokenSource();

        var waiting = state.WaitForReportAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    [Fact]
    public void EmptyReportsAreRejected()
    {
        var state = new VirtualTabletState();
        Assert.Throws<ArgumentException>(() => state.PublishReport(ReadOnlyMemory<byte>.Empty));
    }
}

public class UsbIpServerTests
{
    [Fact]
    public async Task ServerAnswersADeviceListOnAnEphemeralLoopbackPort()
    {
        var server = new UsbIpServer(0);
        server.Start();
        try
        {
            Assert.InRange(server.Port, 1, ushort.MaxValue);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var client = new TcpClient { NoDelay = true };
            await client.ConnectAsync(IPAddress.Loopback, server.Port, timeout.Token);
            await using var stream = client.GetStream();

            var request = new byte[UsbIpOpHeader.Size];
            UsbIpOpHeader.Create(UsbIpProtocol.OpRequestDevList).Write(request);
            await stream.WriteAsync(request, timeout.Token);

            var reply = new byte[UsbIpOpHeader.Size + 4 + UsbIpDeviceInfo.Size];
            await stream.ReadExactlyAsync(reply, timeout.Token);

            var header = UsbIpOpHeader.Parse(reply);
            Assert.Equal(UsbIpProtocol.Version, header.Version);
            Assert.Equal(UsbIpProtocol.OpReplyDevList, header.Command);
            Assert.Equal(UsbIpProtocol.StatusOk, (int)header.Status);
            Assert.Equal(1u, UsbIpProtocol.ReadUInt32(reply.AsSpan(UsbIpOpHeader.Size)));
            Assert.Equal(UsbIpDeviceInfo.Tablet, UsbIpDeviceInfo.Parse(reply.AsSpan(UsbIpOpHeader.Size + 4)));
            // The client may read the bytes before the server resumes after its awaited send.
            while (server.DevicesEnumerated == 0) await Task.Delay(1, timeout.Token);
            Assert.Equal(1L, server.DevicesEnumerated);
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    [Fact]
    public async Task UnknownBusIdIsRejectedWithTheBareHeader()
    {
        var server = new UsbIpServer(0);
        server.Start();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var client = new TcpClient { NoDelay = true };
            await client.ConnectAsync(IPAddress.Loopback, server.Port, timeout.Token);
            await using var stream = client.GetStream();

            var request = new byte[UsbIpOpHeader.Size + UsbIpDeviceInfo.BusIdLength];
            UsbIpOpHeader.Create(UsbIpProtocol.OpRequestImport).Write(request);
            UsbIpProtocol.WriteFixedAscii(request.AsSpan(UsbIpOpHeader.Size), "9-9");
            await stream.WriteAsync(request, timeout.Token);

            var reply = new byte[UsbIpOpHeader.Size];
            await stream.ReadExactlyAsync(reply, timeout.Token);

            var header = UsbIpOpHeader.Parse(reply);
            Assert.Equal(UsbIpProtocol.OpReplyImport, header.Command);
            Assert.Equal((uint)UsbIpProtocol.StatusError, header.Status);
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    [Fact]
    public async Task StartingOnAnOccupiedPortFailsCleanlyInsteadOfNullReference()
    {
        // Regression: the retry log called the nullable Trace delegate without ?.Invoke, so a port conflict
        // surfaced as NullReferenceException and hid the real reason.
        using var blocker = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        blocker.Start();
        var port = ((System.Net.IPEndPoint)blocker.LocalEndpoint).Port;

        var server = new Touchpad2Tablet.VirtualTablet.UsbIpServer(port);
        try
        {
            var threw = Record.Exception(() => server.Start());
            Assert.NotNull(threw);
            Assert.IsNotType<NullReferenceException>(threw);
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    [Fact]
    public async Task TheReportQueueIsBoundedAndKeepsTheNewest()
    {
        // A stalled reader must not make the queue grow all game long: the oldest samples are dropped so the pen
        // stays as close to "now" as the queue allows.
        Assert.Equal(16, VirtualTabletState.MaxPendingReports);

        var state = new VirtualTabletState();
        for (var i = 0; i < VirtualTabletState.MaxPendingReports + 10; i++)
            state.PublishReport(new byte[] { 2, (byte)i });

        var taken = 0;
        byte last = 0;
        while (true)
        {
            using var timeout = new CancellationTokenSource(50);
            try
            {
                var report = await state.WaitForReportAsync(timeout.Token);
                taken++;
                last = report[1];
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        Assert.Equal(VirtualTabletState.MaxPendingReports, taken);
        Assert.Equal(VirtualTabletState.MaxPendingReports + 9, last);
    }
}
