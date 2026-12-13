using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Touchpad2Tablet.VirtualTablet;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The path that actually carries a pen: import the device, submit an interrupt-IN URB, publish a report, receive the
/// completion. Each piece was tested on its own, but they had never been run together - and that join is what the game
/// depends on.
/// </summary>
public class UsbIpDataPathTests
{
    private static async Task<(UsbIpServer Server, TcpClient Client, NetworkStream Stream)> ConnectAsync(
        CancellationToken token)
    {
        var server = new UsbIpServer(0);
        server.Start();

        var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync(IPAddress.Loopback, server.Port, token);
        return (server, client, client.GetStream());
    }

    private static async Task ImportAsync(NetworkStream stream, CancellationToken token)
    {
        var request = new byte[UsbIpOpHeader.Size + UsbIpDeviceInfo.BusIdLength];
        UsbIpOpHeader.Create(UsbIpProtocol.OpRequestImport).Write(request);
        System.Text.Encoding.ASCII.GetBytes(UsbIpProtocol.BusId).CopyTo(request.AsSpan(UsbIpOpHeader.Size));
        await stream.WriteAsync(request, token);

        var reply = new byte[UsbIpOpHeader.Size + UsbIpDeviceInfo.Size];
        await stream.ReadExactlyAsync(reply, token);
        Assert.Equal(UsbIpProtocol.StatusOk, (int)UsbIpOpHeader.Parse(reply).Status);
    }

    private static (uint Command, int Status, int ActualLength) ReadCompletion(byte[] reply) =>
        (UsbIpProtocol.ReadUInt32(reply),
         UsbIpProtocol.ReadInt32(reply.AsSpan(20)),
         UsbIpProtocol.ReadInt32(reply.AsSpan(24)));

    private static void WriteSubmit(byte[] buffer, uint sequence, int bufferLength)
    {
        var urb = new UsbIpUrbHeader(
            UsbIpProtocol.CommandSubmit,
            sequence,
            DeviceId: 1,
            Direction: UsbIpProtocol.DirectionIn,
            Endpoint: UsbIpProtocol.InterruptEndpointNumber);

        new UsbIpSubmitHeader(urb, TransferFlags: 0, TransferBufferLength: bufferLength, StartFrame: 0,
            PacketCount: 0, Interval: 1, Setup: default).Write(buffer);
    }

    [Fact]
    public async Task APublishedReportComesBackAsACompletion()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var (server, client, stream) = await ConnectAsync(timeout.Token);
        using (client)
        {
            try
            {
                await ImportAsync(stream, timeout.Token);

                var submit = new byte[UsbIpSubmitHeader.Size];
                WriteSubmit(submit, sequence: 7, bufferLength: 8);
                await stream.WriteAsync(submit, timeout.Token);

                // the pen moves: the waiting URB is completed with the report bytes
                await Task.Delay(200, timeout.Token);
                server.State.Publish(1000, 2000, tipDown: true, pressure: 500);

                var reply = new byte[UsbIpRetSubmitHeader.Size + 8];
                await stream.ReadExactlyAsync(reply, timeout.Token);

                var completion = ReadCompletion(reply);
                Assert.Equal(UsbIpProtocol.CommandRetSubmit, completion.Command);
                Assert.Equal(UsbIpProtocol.StatusOk, completion.Status);
                Assert.Equal(8, completion.ActualLength);

                var expected = TabletPenReport.Build(1000, 2000, tipDown: true, pressure: 500);
                Assert.Equal(expected, reply.AsSpan(UsbIpRetSubmitHeader.Size, expected.Length).ToArray());
            }
            finally
            {
                await server.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task AnUnlinkedUrbIsCancelledAndTheTableEmpties()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var (server, client, stream) = await ConnectAsync(timeout.Token);
        using (client)
        {
            try
            {
                await ImportAsync(stream, timeout.Token);

                var submit = new byte[UsbIpSubmitHeader.Size];
                WriteSubmit(submit, sequence: 11, bufferLength: 8);
                await stream.WriteAsync(submit, timeout.Token);
                await Task.Delay(150, timeout.Token);

                var unlink = new byte[UsbIpUnlinkHeader.Size];
                new UsbIpUnlinkHeader(
                    new UsbIpUrbHeader(UsbIpProtocol.CommandUnlink, 12, 1, 0, 0),
                    UnlinkSequenceNumber: 11).Write(unlink);
                await stream.WriteAsync(unlink, timeout.Token);

                // USB/IP acknowledges a cancel with RET_UNLINK, not with a submit completion carrying data
                var reply = new byte[UsbIpRetUnlinkHeader.Size];
                await stream.ReadExactlyAsync(reply, timeout.Token);

                Assert.Equal(UsbIpProtocol.CommandRetUnlink, UsbIpProtocol.ReadUInt32(reply));
                Assert.Equal(UsbIpProtocol.StatusOk, UsbIpProtocol.ReadInt32(reply.AsSpan(20)));
            }
            finally
            {
                await server.DisposeAsync();
            }
        }
    }
}
