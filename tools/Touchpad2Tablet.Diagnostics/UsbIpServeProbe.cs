using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Runs the virtual tablet's USB/IP server in the foreground so the signed client driver can be
/// pointed at it. It exists to verify real enumeration by Windows (the self-test only proves the
/// wire protocol): start this, then
/// <c>usbip attach -r 127.0.0.1 -b 1-1</c> in another shell.
///
/// Reports are published on a slow heartbeat so the interrupt endpoint stays alive and a consumer
/// can prove it reads data; the pen is parked in the middle, never clicking.
/// </summary>
internal static class UsbIpServeProbe
{
    public static int Run(string[] args)
    {
        var port = UsbIpServer.DefaultPort;
        if (args.Length > 0 && int.TryParse(args[0], out var parsed))
            port = parsed;

        var seconds = 0;
        if (args.Length > 1 && int.TryParse(args[1], out var parsedSeconds))
            seconds = parsedSeconds;

        UsbIpServer.Trace = message => Console.WriteLine("  " + message);
        var server = new UsbIpServer(port);
        server.Start();
        Console.WriteLine($"usbip: listening on 127.0.0.1:{server.Port} busid=1-1 vid=0x{TabletDescriptors.VendorId:X4} "
            + $"pid=0x{TabletDescriptors.ProductId:X4} report={TabletPenReport.Length}B");
        Console.WriteLine("usbip: attach with: usbip.exe attach -r 127.0.0.1 -b 1-1");
        if (args.Contains("--sweep", StringComparer.OrdinalIgnoreCase))
            Console.WriteLine("usbip: WARNING --sweep drags the real mouse cursor while the device is attached");

        try
        {
            var deadline = seconds > 0 ? DateTime.UtcNow.AddSeconds(seconds) : DateTime.MaxValue;
            var sweep = args.Contains("--sweep", StringComparer.OrdinalIgnoreCase);
            var x = TabletPenReport.MaxX / 2;
            var nextReport = DateTime.UtcNow;
            while (DateTime.UtcNow < deadline)
            {
                // Park the pen in the middle: in range, no tip, no pressure.
                server.State.Publish((ushort)x, TabletPenReport.MaxY / 2, tipDown: false, pressure: 0);

                if (DateTime.UtcNow >= nextReport)
                {
                    // Visible proof of what the host is doing: control transfers and interrupt reads.
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] devlist={server.DevicesEnumerated} "
                        + $"submits={server.SubmitsCompleted} unlinks={server.UnlinksHandled} "
                        + $"reports={server.ReportsSent} published={server.State.Version}");
                    nextReport = DateTime.UtcNow.AddSeconds(2);
                }

                Thread.Sleep(50);
            }

            Console.WriteLine($"usbip: stopped. devlist={server.DevicesEnumerated} submits={server.SubmitsCompleted} "
                + $"unlinks={server.UnlinksHandled} reports={server.ReportsSent} version={server.State.Version}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("usbip: " + ex.Message);
            return 1;
        }
        finally
        {
            server.StopAsync().GetAwaiter().GetResult();
            server.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}
