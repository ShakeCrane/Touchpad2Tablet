using System.Net;
using System.Net.Sockets;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class GraphireReportTests
{
    [Fact]
    public void MaximalReportMatchesGoldenBytes()
    {
        // Status 0x81 (near proximity + tip), X 10208, Y 7424, pressure 511, one padding byte.
        var report = GraphireReport.Build(10208, 7424, tipDown: true, pressure: 511);
        Assert.Equal(9, report.Length);
        Assert.Equal("0281E027001DFF0100", Convert.ToHexString(report));
    }

    [Fact]
    public void IdleReportMatchesGoldenBytes()
    {
        // No tip and no pressure, still in proximity, so byte 1 keeps only the 0x80 bit.
        var report = GraphireReport.Build(0, 0, tipDown: false, pressure: 0);
        Assert.Equal("028000000000000000", Convert.ToHexString(report));
    }

    [Fact]
    public void OutOfProximityClearsTheProximityBit()
    {
        var report = GraphireReport.Build(0, 0, tipDown: false, pressure: 0, nearProximity: false);
        Assert.Equal("020000000000000000", Convert.ToHexString(report));
    }

    [Fact]
    public void PressureIsClampedToTheTenBitField()
    {
        var report = GraphireReport.Build(0, 0, tipDown: true, pressure: 4000);
        Assert.Equal(0xFF, report[6]);
        Assert.Equal(0x01, report[7]);
        Assert.Equal(0x01, report[7] & 0x03);
    }

    [Fact]
    public void CoordinatesUseLittleEndianByteOrder()
    {
        var report = GraphireReport.Build(0x1234, 0x5678, tipDown: true, pressure: 0x0102);
        Assert.Equal(0x34, report[2]);
        Assert.Equal(0x12, report[3]);
        Assert.Equal(0x78, report[4]);
        Assert.Equal(0x56, report[5]);
        Assert.Equal(0x02, report[6]);
        Assert.Equal(0x01, report[7]);
    }
}

public class TabletDescriptorTests
{
    [Fact]
    public void DeviceDescriptorIsTheCte440Identity()
    {
        Assert.Equal("12010002000000406A051500000101020301", Convert.ToHexString(TabletDescriptors.DeviceDescriptor.AsSpan()));
        Assert.Equal(18, TabletDescriptors.DeviceDescriptor.Length);
        Assert.Equal(0x056A, TabletDescriptors.VendorId);
        Assert.Equal(0x0015, TabletDescriptors.ProductId);
    }

    [Fact]
    public void ConfigurationDescriptorTotalsThirtyFourBytes()
    {
        // config(9) + interface(9) + HID(9) + endpoint(7); the HID report length is 101 = 0x0065.
        var descriptor = TabletDescriptors.ConfigurationDescriptor;
        Assert.Equal(34, descriptor.Length);
        Assert.Equal(
            "09022200010100803209040000010300000009211101000122650007058103400001",
            Convert.ToHexString(descriptor.AsSpan()));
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
    public void ReportDescriptorDeclaresExactlyTheNineByteGraphireReport()
    {
        var descriptor = TabletDescriptors.ReportDescriptor;

        // 8 data bytes behind report id 2: status bits, X, Y, pressure and the auxiliary byte.
        Assert.Equal(101, descriptor.Length);
        Assert.Equal("050D0902A10185020920A100", Convert.ToHexString(descriptor.AsSpan(0, 12)));
        Assert.Equal(GraphireReport.ReportId, descriptor[7]);

        // Logical maxima of the CTE-440: 10208 wide, 7424 high, 511 pressure levels.
        Assert.Contains("26E027", Convert.ToHexString(descriptor.AsSpan()));
        Assert.Contains("26001D", Convert.ToHexString(descriptor.AsSpan()));
        Assert.Contains("26FF01", Convert.ToHexString(descriptor.AsSpan()));

        // Six padding bits and two auxiliary buttons close the last data byte, then both collections end.
        Assert.Equal("750695018103095A095B15002501750195028102", Convert.ToHexString(descriptor.AsSpan(79, 20)));
        Assert.Equal("C0C0", Convert.ToHexString(descriptor.AsSpan()[^2..]));
    }

    [Fact]
    public void StringDescriptorsCarryTheirUtf16Text()
    {
        Assert.Equal("04030904", Convert.ToHexString(TabletDescriptors.LanguageDescriptor.AsSpan()));

        var product = TabletDescriptors.ProductString;
        Assert.Equal(product.Length, product[0]);
        Assert.Equal(TabletDescriptors.DescriptorTypeString, product[1]);
        Assert.Equal(
            "Touchpad2Tablet Virtual Tablet (CTE-440 compatible)",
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
        Assert.Equal(0x05, buffer[300]);                                       // idVendor high byte
        Assert.Equal(0x6A, buffer[301]);
        Assert.Equal(0x00, buffer[302]);                                       // idProduct
        Assert.Equal(0x15, buffer[303]);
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
    public void CompletionHeadersAreFortyAndFortyEightBytes()
    {
        Assert.Equal(40, UsbIpRetSubmitHeader.Size);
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
        Assert.Equal(GraphireReport.Build(0, 0, false, 0, nearProximity: false), state.CurrentReport);
    }

    [Fact]
    public async Task PublishWakesTheWaitingTransfer()
    {
        var state = new VirtualTabletState();
        var waiting = state.WaitForReportAsync(CancellationToken.None);
        Assert.False(waiting.IsCompleted);

        state.Publish(10208, 7424, tipDown: true, pressure: 511);

        Assert.Equal(GraphireReport.Build(10208, 7424, true, 511), await waiting);
        Assert.Equal(1, state.Version);
    }

    [Fact]
    public async Task BurstIsDeliveredInPublishOrder()
    {
        var state = new VirtualTabletState();
        var first = GraphireReport.Build(1, 1, true, 1);
        var second = GraphireReport.Build(2, 2, true, 2);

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
        Assert.Equal(GraphireReport.Build((ushort)(published - 1), 0, true, 0), reports[^1]);
        Assert.Equal(GraphireReport.Build(4, 0, true, 0), reports[0]);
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
}
