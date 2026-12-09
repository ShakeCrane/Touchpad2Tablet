using System.Diagnostics;
using System.Runtime.InteropServices;
using HidSharp;
using Touchpad2Tablet.VirtualTablet;

namespace OtdEnumProbe;

/// <summary>
/// Answers "does OpenTabletDriver see the virtual tablet" with the library OTD actually uses, and - with
/// <c>--attach</c> - does the attach itself, so the device is enumerated by the very process that created it.
/// The difference between the HidSharpCore list and a plain SetupAPI list is what a game can and cannot find.
/// </summary>
internal static class Program
{
    private const int TargetVendor = 0x172F;  // Waltop: the id the virtual tablet claims
    private const int TargetProduct = 0x0032; // Slim Tablet 5.8", a configuration OTD ships

    private static int Main(string[] args)
    {
        if (!args.Contains("--attach", StringComparer.OrdinalIgnoreCase))
            return Report();

        var client = FindClient();
        if (client is null)
        {
            Console.WriteLine("FAIL: usbip.exe not found (set T2T_USBIP_PATH)");
            return 1;
        }

        var server = new UsbIpServer(UsbIpServer.DefaultPort);
        var port = 0;
        try
        {
            server.Start();
            var attach = Run(client, "attach -r 127.0.0.1 -b 1-1");
            if (attach.ExitCode != 0)
            {
                Console.WriteLine("FAIL: attach failed: " + attach.Output.Trim());
                return 1;
            }

            port = ParsePort(attach.Output);
            Thread.Sleep(4000); // give the HID stack a moment to publish the interface

            var result = Report();

            // Keep the endpoint busy so the device is definitely alive while the lists are taken.
            for (var i = 0; i < 3; i++)
            {
                server.State.Publish(TabletPenReport.MaxX / 2, TabletPenReport.MaxY / 2, tipDown: false, pressure: 0);
                Thread.Sleep(150);
            }

            Console.WriteLine($"server: submits={server.SubmitsCompleted} reports={server.ReportsSent}");

            // --hold keeps the device attached so another program (osu!lazer) can be started while it exists.
            var holdIndex = Array.FindIndex(args, a => a.Equals("--hold", StringComparison.OrdinalIgnoreCase));
            if (holdIndex >= 0)
            {
                var seconds = holdIndex + 1 < args.Length && int.TryParse(args[holdIndex + 1], out var parsed)
                    ? parsed
                    : 60;
                Console.WriteLine($"holding for {seconds}s");
                var deadline = DateTime.UtcNow.AddSeconds(seconds);
                while (DateTime.UtcNow < deadline)
                {
                    server.State.Publish(TabletPenReport.MaxX / 2, TabletPenReport.MaxY / 2, tipDown: false, pressure: 0);
                    Thread.Sleep(100);
                }
            }

            return result;
        }
        finally
        {
            if (port > 0)
                Run(client, $"detach -p {port}");
            try { server.StopAsync().GetAwaiter().GetResult(); } catch { }
        }
    }

    private static int Report()
    {
        var library = DeviceList.Local.GetHidDevices().ToList();
        var libraryPaths = library.Select(device => device.DevicePath).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var system = EnumerateInterfacePaths();
        var missing = system.Where(path => !libraryPaths.Contains(path)).ToList();
        var targets = library.Where(device => device.VendorID == TargetVendor && device.ProductID == TargetProduct).ToList();

        Console.WriteLine($"setupapi:    {system.Count} HID interface(s)");
        Console.WriteLine($"hidsharpcore:{library.Count,3} HID device(s) OTD's library accepted");
        foreach (var path in system.Where(path => path.Contains("172F", StringComparison.OrdinalIgnoreCase)))
            Console.WriteLine("  setupapi has: " + path);
        foreach (var path in missing)
            Console.WriteLine("  dropped by hidsharpcore: " + path);

        if (targets.Count > 0)
        {
            Console.WriteLine($"PASS: HidSharpCore lists {targets.Count} device(s) with id {TargetVendor:X4}:{TargetProduct:X4}");
            return 0;
        }

        Console.WriteLine($"FAIL: HidSharpCore lists no device with id {TargetVendor:X4}:{TargetProduct:X4}");
        return 1;
    }

    // ---------------------------------------------------------------- minimal SetupAPI enumeration

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int Size;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid guid);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr parent, uint flags);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid classGuid, uint index,
        ref SpDeviceInterfaceData data);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref SpDeviceInterfaceData data,
        IntPtr detail, int size, ref int required, IntPtr info);

    private static List<string> EnumerateInterfacePaths()
    {
        var paths = new List<string>();
        HidD_GetHidGuid(out var guid);

        var set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, 0x12); // PRESENT | DEVICEINTERFACE
        if (set == IntPtr.Zero || set == new IntPtr(-1))
            return paths;

        var data = new SpDeviceInterfaceData { Size = Marshal.SizeOf<SpDeviceInterfaceData>() };
        for (uint i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref data); i++)
        {
            var required = 0;
            SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, ref required, IntPtr.Zero);
            if (required <= 0)
                continue;

            var buffer = Marshal.AllocHGlobal(required);
            try
            {
                Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? 8 : 6);
                if (SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, ref required, IntPtr.Zero))
                    paths.Add(Marshal.PtrToStringUni(IntPtr.Add(buffer, 4)) ?? "");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        return paths.Where(path => path.Length > 0).ToList();
    }

    // ---------------------------------------------------------------- usbip client

    private static string? FindClient()
    {
        var env = Environment.GetEnvironmentVariable("T2T_USBIP_PATH");
        if (!string.IsNullOrEmpty(env) && File.Exists(env))
            return env;

        foreach (var candidate in new[]
                 {
                     @"C:\Program Files\USBip\usbip.exe",
                     @"C:\Program Files (x86)\USBip\usbip.exe"
                 })
        {
            if (File.Exists(candidate))
                return candidate;
        }

        foreach (var folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';',
                     StringSplitOptions.RemoveEmptyEntries))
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
