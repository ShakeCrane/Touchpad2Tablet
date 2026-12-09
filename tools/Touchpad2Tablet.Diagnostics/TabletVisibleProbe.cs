using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Touchpad2Tablet.Core.Hid;
using Touchpad2Tablet.VirtualTablet;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Proves that the virtual tablet really becomes a device Windows can enumerate: it starts the USB/IP server,
/// attaches it with the signed client driver, and then looks for the tablet the same way a game would - as a
/// HID collection with the pen usage page. The wire-protocol self test cannot answer this question, and "osu
/// does not see a tablet" is exactly the complaint this is meant to settle without a human in the loop.
/// </summary>
internal static class TabletVisibleProbe
{
    public static int Run(string[] args)
    {
        var client = FindClient();
        if (client is null)
        {
            Console.WriteLine("FAIL: usbip.exe not found; install the USB/IP client (tools\\install-virtual-tablet.ps1) first");
            return 1;
        }

        var failures = 0;
        UsbIpServer.Trace = _ => { };
        // usbip.exe has no port switch: the attach goes to the default port, so the server must listen there.
        var server = new UsbIpServer(UsbIpServer.DefaultPort);
        try
        {
            server.Start();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAIL: port {UsbIpServer.DefaultPort} is not available ({ex.Message}); "
                + "close Touchpad2Tablet (or any other session using the virtual tablet) and retry");
            return 1;
        }

        Console.WriteLine($"server: listening on 127.0.0.1:{server.Port} busid=1-1");

        var port = 0;
        try
        {
            var attach = Run(client, $"attach -r 127.0.0.1 -b 1-1");
            if (attach.ExitCode != 0)
            {
                Console.WriteLine($"FAIL: attach failed: {attach.Output.Trim()}");
                return 1;
            }

            // The port number is what detach needs, and it is the only handle the client gives back.
            port = ParsePort(attach.Output);

            var device = WaitForTablet(TimeSpan.FromSeconds(20));
            var present = device is not null;
            Console.WriteLine($"  device present      {(present ? "PASS" : "FAIL")}  "
                + (present ? $"{device!.VendorId:X4}:{device.ProductId:X4} {device.ProductName}" : "not enumerated"));
            if (!present)
                failures++;

            if (device is not null)
            {
                // Digitizer (0x0D/0x01) is intentional: a Pen (0x02) collection would let Windows attach its
                // own pen gestures to the virtual tablet and fight the game for the input.
                var isDigitizer = device.UsagePage == 0x0D;
                Console.WriteLine($"  digitizer          {(isDigitizer ? "PASS" : "FAIL")}  "
                    + $"interface=0x{device.UsagePage:X2}/0x{device.Usage:X2} "
                    + $"(0x01=Digitizer by design, 0x02=Pen)");
                if (!isDigitizer)
                    failures++;

                var rawVisible = RawInputContainsTablet(out var rawUsage);
                Console.WriteLine($"  raw input visible   {(rawVisible ? "PASS" : "FAIL")}  "
                    + (rawVisible ? $"usage page 0x{rawUsage:X2} (this is what a game enumerates)" : "not listed"));
                if (!rawVisible)
                    failures++;

                // osu!lazer detects tablets through OpenTabletDriver, whose HID layer refuses to open devices
                // whose top-level usage is Generic Desktop pointer/keyboard or Digitizer Pen/TouchScreen/
                // TouchPad. Generic Digitizer (0x0D/0x01) is precisely what keeps this device eligible, so this
                // check guards against "fixing" the descriptor into something lazer would ignore.
                // Replicate the three steps OpenTabletDriver's HID layer performs before it will even list a
                // device, so a "lazer does not see it" report can be answered with the step that failed.
                var (openable, detail) = ProbeOpen(device.DevicePath);
                Console.WriteLine($"  openable like otd   {(openable ? "PASS" : "FAIL")}  {detail}");
                if (!openable)
                    failures++;

                var restricted = IsRestrictedForTabletDriver(device.UsagePage, device.Usage);
                Console.WriteLine($"  otd would accept    {(!restricted ? "PASS" : "FAIL")}  "
                    + $"0x{device.UsagePage:X2}/0x{device.Usage:X2} "
                    + (restricted ? "(restricted: OTD filters it out)" : "(allowed; Pen 0x02 would be filtered out)"));
                if (restricted)
                    failures++;

                var expected = TabletPenReport.Length; // the constant already includes the report id
                var lengthOk = device.InputReportByteLength == expected;
                Console.WriteLine($"  report length       {(lengthOk ? "PASS" : "FAIL")}  "
                    + $"{device.InputReportByteLength}B (expected {expected}B)");
                if (!lengthOk)
                    failures++;

                // Reading back through HID is not how the app consumes input (it uses raw input), so the
                // evidence is the server side: reports handed to the host's interrupt endpoint.
                var before = server.ReportsSent;
                for (var i = 0; i < 3; i++)
                {
                    server.State.Publish((ushort)(TabletPenReport.MaxX / 2 + i * 100),
                        TabletPenReport.MaxY / 2, tipDown: false, pressure: 0);
                    Thread.Sleep(200);
                }

                Thread.Sleep(500);
                var sent = server.ReportsSent - before;
                var streaming = sent > 0;
                Console.WriteLine($"  endpoint delivery   {(streaming ? "PASS" : "FAIL")}  "
                    + $"{sent} report(s) handed to the host, submits={server.SubmitsCompleted}");
                if (!streaming)
                    failures++;
            }
        }
        finally
        {
            if (port > 0)
                Run(client, $"detach -p {port}");
            try { server.StopAsync().GetAwaiter().GetResult(); } catch { }
        }

        Console.WriteLine(failures == 0
            ? "PASS: the virtual tablet is visible to Windows as a pen digitizer and streams reports"
            : $"FAIL: {failures} check(s) failed");

        // --hold <seconds> keeps the device attached after the checks, so another program (a game) can be
        // started while it is present. Without it the probe detaches immediately, which is the normal case.
        if (failures == 0 && args.Length > 0 && args[0].Equals("--hold", StringComparison.OrdinalIgnoreCase))
        {
            var seconds = args.Length > 1 && int.TryParse(args[1], out var parsed) ? parsed : 60;
            Console.WriteLine($"holding the tablet for {seconds}s; start the game now");
            var deadline = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < deadline)
            {
                server.State.Publish(TabletPenReport.MaxX / 2, TabletPenReport.MaxY / 2, tipDown: false, pressure: 0);
                Thread.Sleep(100);
            }

            Console.WriteLine($"held. reports={server.ReportsSent}");
        }

        return failures == 0 ? 0 : 1;
    }

    private static HidDeviceInfo? WaitForTablet(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var (devices, _) = HidDeviceEnumerator.EnumerateDetailed();
            var tablet = devices.FirstOrDefault(device =>
                device.VendorId == TabletDescriptors.VendorId && device.ProductId == TabletDescriptors.ProductId);
            if (tablet is not null)
                return tablet;
            Thread.Sleep(500);
        }

        return null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public IntPtr Handle;
        public uint Type;
    }

    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceList([Out] RawInputDevice[]? list, ref uint count, uint size);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, IntPtr data, ref uint size);

    /// <summary>True when the tablet shows up in the raw input device list, which is what a game reads.</summary>
    private static bool RawInputContainsTablet(out ushort usagePage)
    {
        usagePage = 0;
        uint count = 0;
        var size = (uint)Marshal.SizeOf<RawInputDevice>();
        if (GetRawInputDeviceList(null, ref count, size) == uint.MaxValue || count == 0)
            return false;

        var list = new RawInputDevice[count];
        if (GetRawInputDeviceList(list, ref count, size) == uint.MaxValue)
            return false;

        foreach (var device in list)
        {
            if (device.Type != 2) // RIM_TYPEHID
                continue;

            var info = Marshal.AllocHGlobal(64);
            try
            {
                uint infoSize = 32;
                Marshal.WriteInt32(info, 32);
                if (GetRawInputDeviceInfo(device.Handle, 0x2000000b, info, ref infoSize) == uint.MaxValue)
                    continue;

                var vendor = Marshal.ReadInt32(info, 8);
                var product = Marshal.ReadInt32(info, 12);
                if (vendor != TabletDescriptors.VendorId || product != TabletDescriptors.ProductId)
                    continue;

                usagePage = (ushort)Marshal.ReadInt16(info, 20);
                return usagePage == 0x0D;
            }
            finally
            {
                Marshal.FreeHGlobal(info);
            }
        }

        return false;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, uint share,
        IntPtr security, uint disposition, uint flags, IntPtr template);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetAttributes(SafeFileHandle device, ref HidAttributes attributes);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr data);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool HidD_GetManufacturerString(SafeFileHandle device, StringBuilder buffer, int length);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool HidD_GetProductString(SafeFileHandle device, StringBuilder buffer, int length);

    [DllImport("hid.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool HidD_GetSerialNumberString(SafeFileHandle device, StringBuilder buffer, int length);

    [DllImport("hid.dll")]
    private static extern bool HidD_FreePreparsedData(IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct HidAttributes
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    /// <summary>
    /// Opens the device the way OpenTabletDriver does (no access, shared read/write) and then asks for the
    /// attributes and the preparsed data. Any of the three failing means OTD never sees the device at all,
    /// which is a different problem from "it sees it but does not match the config".
    /// </summary>
    private static (bool Ok, string Detail) ProbeOpen(string path)
    {
        try
        {
            using var handle = CreateFileW(path, 0, 3 /* FILE_SHARE_READ|WRITE */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero);
            if (handle.IsInvalid)
                return (false, $"CreateFile failed: {Marshal.GetLastWin32Error()}");

            var attributes = new HidAttributes { Size = Marshal.SizeOf<HidAttributes>() };
            if (!HidD_GetAttributes(handle, ref attributes))
                return (false, $"HidD_GetAttributes failed: {Marshal.GetLastWin32Error()}");

            if (!HidD_GetPreparsedData(handle, out var preparsed))
                return (false, $"HidD_GetPreparsedData failed: {Marshal.GetLastWin32Error()}");

            HidD_FreePreparsedData(preparsed);

            // OpenTabletDriver's HID layer also reads all three strings and drops the device when any of them
            // fails, so they are part of "OTD can see this device".
            var missing = new List<string>();
            if (!ReadString(HidD_GetManufacturerString, handle, out _)) missing.Add("manufacturer");
            if (!ReadString(HidD_GetProductString, handle, out _)) missing.Add("product");
            if (!ReadString(HidD_GetSerialNumberString, handle, out _)) missing.Add("serial");

            if (missing.Count > 0)
                return (false, "string descriptor(s) unavailable: " + string.Join(", ", missing));

            return (true, $"opened, {attributes.VendorID:X4}:{attributes.ProductID:X4}, strings and preparsed data ok");
        }
        catch (Exception ex)
        {
            return (false, ex.GetType().Name + ": " + ex.Message);
        }
    }

    private delegate bool StringReader(SafeFileHandle device, StringBuilder buffer, int length);

    private static bool ReadString(StringReader reader, SafeFileHandle handle, out string value)
    {
        var buffer = new StringBuilder(260);
        var ok = reader(handle, buffer, buffer.Capacity);
        value = ok ? buffer.ToString() : "";
        return ok;
    }

    /// <summary>
    /// The usage pairs OpenTabletDriver's HID layer treats as unusable, so a device carrying one is invisible to
    /// osu!lazer no matter how well it works everywhere else.
    /// </summary>
    private static bool IsRestrictedForTabletDriver(ushort usagePage, ushort usage) =>
        (usagePage == 0x01 && usage is 1 or 2 or 6 or 7)
        || (usagePage == 0x0D && usage is 2 or 4 or 5);

    private static string? FindClient()
    {
        var env = Environment.GetEnvironmentVariable("T2T_USBIP_PATH");
        if (!string.IsNullOrEmpty(env) && File.Exists(env))
            return env;

        foreach (var candidate in new[]
                 {
                     Path.Combine(AppContext.BaseDirectory, "usbip.exe"),
                     @"C:\Program Files\USBip\usbip.exe",
                     @"C:\Program Files (x86)\USBip\usbip.exe"
                 })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var folder in path.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(folder.Trim(), "usbip.exe");
                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
            }
        }

        return null;
    }

    private static int ParsePort(string output)
    {
        // usbip prints "New USB device found at ... port 7" or a "port: N" table row depending on the version.
        var match = System.Text.RegularExpressions.Regex.Match(output, @"port\D+(\d+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value, out var port) ? port : 0;
    }

    private static (int ExitCode, string Output) Run(string exe, string arguments)
    {
        var start = new ProcessStartInfo(exe, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = Process.Start(start);
        if (process is null)
            return (-1, "could not start " + exe);

        var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit(20_000);
        return (process.HasExited ? process.ExitCode : -1, output);
    }
}
