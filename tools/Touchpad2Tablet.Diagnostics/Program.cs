using System.Runtime.InteropServices;
using System.Text;
using Touchpad2Tablet.Core.Hid;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Read-only evidence probe. Never installs drivers, never touches the physical touchpad driver
/// and never writes to a real pen tablet. Output-device probing only writes to a collection the
/// caller explicitly selects.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        var command = args.Length == 0 ? "list" : args[0].ToLowerInvariant();
        try
        {
            return command switch
            {
                "ptp-bench" => DecodeBenchmark.Run(),
                "ptp-selftest" => CheckTouchpads(),
                "list" => List(args.Skip(1).ToArray()),
                "descriptor" => Descriptor(args.Skip(1).ToArray()),
                "vmulti" => VMulti(args.Skip(1).ToArray()),
                "vmulti-write" => VirtualPenProbe.Run(args.Skip(1).ToArray()),
                "pointers" => Pointers(),
                "synthetic-pen" => SyntheticPenProbe.Run(args.Skip(1).ToArray()),
                "sendinput" => InputInjectionControls.Run(),
                "pen-verify" => PenVerifyProbe.Run(args.Skip(1).ToArray()),
                "pen-matrix" => PenMatrixProbe.Run(args.Skip(1).ToArray()),
                "sysinfo" => SystemInfoProbe.Run(),
                "vmulti-pen" => VMultiPenProbe.Run(args.Skip(1).ToArray()),
                "pipeline-test" => PipelineTestProbe.Run(args.Skip(1).ToArray()),
                "ptp-caps" => PtpCapsProbe.Run(args.Skip(1).ToArray()),
                "frame-pipeline" => FramePipelineProbe.Run(args.Skip(1).ToArray()),
                "game-screen" => GameScreenProbe.Run(args.Skip(1).ToArray()),
                "game-click" => GameClickProbe.Run(args.Skip(1).ToArray()),
                "vmulti-latency" => VMultiLatencyProbe.Run(args.Skip(1).ToArray()),
                "game-screen-tablet" => TabletGameProbe.Run(args.Skip(1).ToArray()),
                "tablet-gesture" => TabletGestureProbe.Run(args.Skip(1).ToArray()),
                "tablet-visible" => TabletVisibleProbe.Run(args.Skip(1).ToArray()),
                "verify-verdict" => VerifyVerdictProbe.Run(args.Skip(1).ToArray()),
                "decode-failure" => DecodeFailureProbe.Run(args.Skip(1).ToArray()),
            "usbip-selftest" => UsbIpSelfTestProbe.Run(),
                "usbip-serve" => UsbIpServeProbe.Run(args.Skip(1).ToArray()),
                "hidsharp" => HidSharpProbe.Run(args.Skip(1).ToArray()),
                _ => Usage()
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAILED: " + ex);
            return 2;
        }
    }

    private static int CheckTouchpads()
    {
        var devices = AsusTouchpad.TouchpadNative.Enumerate();
        try
        {
            if (devices.Count == 0) { Console.WriteLine("No Precision Touchpad detected"); return 2; }
            int result = 0;
            foreach (var device in devices)
            {
                var check = AsusTouchpad.DescriptorCheck.Run(device);
                Console.WriteLine($"{device.Vendor:X4}:{device.Product:X4} bus={device.Connection} bytes={device.InputLength} check={check}");
                if (check != "ok") result = 1;
            }
            return result;
        }
        finally { foreach (var device in devices) device.Dispose(); }
    }

    private static int Usage()
    {
        Console.WriteLine(
            """
            Touchpad2Tablet.Diagnostics - HID evidence probe

              ptp-bench            time synthetic in-memory HID decoding, no output device required
              ptp-selftest         verify each Precision Touchpad descriptor using in-memory input reports
              list [filter]        list every present HID collection with its real caps
              descriptor <filter>  hex dump the report descriptor of matching collections
              vmulti [filter]      inspect candidate virtual pen control channels
              usbip-selftest       drive the virtual USB/IP tablet over loopback, asserting every descriptor
            """);
        return 1;
    }

    private static IReadOnlyList<HidDeviceInfo> Enumerate(string? filter) =>
        Filter(HidDeviceEnumerator.Enumerate(), filter);

    private static int List(string[] args)
    {
        var (all, failures) = HidDeviceEnumerator.EnumerateDetailed();
        var devices = Filter(all, args.FirstOrDefault());
        Console.WriteLine($"HID collections: {devices.Count} (failed to inspect: {failures.Count})");

        foreach (var group in devices.GroupBy(d => d.DeviceGroupKey))
        {
            Console.WriteLine();
            Console.WriteLine("=== " + group.Key);
            foreach (var device in group)
            {
                var collections = string.Join(
                    ", ",
                    device.LinkCollections
                        .Where(c => c.NodeType == 4 || c.NodeType == 5)
                        .Select(c => $"{c.UsagePage:X2}/{c.Usage:X2}{(c.NodeType == 4 ? "" : "(logical)")}"));

                Console.WriteLine(
                    $"  {device.VendorId:X4}:{device.ProductId:X4} v{device.VersionNumber:X4}"
                    + $"  this={device.UsagePage:X2}/{device.Usage:X2}"
                    + $"  in/out/feat={device.InputReportByteLength}/{device.OutputReportByteLength}/{device.FeatureReportByteLength}"
                    + $"  links={device.LinkCollections.Count}");
                Console.WriteLine($"    product=\"{device.ProductName}\" mfg=\"{device.ManufacturerName}\"");
                if (!string.IsNullOrEmpty(device.SerialNumber))
                    Console.WriteLine($"    serial=\"{device.SerialNumber}\"");
                Console.WriteLine($"    collections={collections}");
                Console.WriteLine($"    path={device.DevicePath}");
            }
        }

        if (failures.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("=== could not inspect");
            foreach (var (path, error) in failures)
                Console.WriteLine($"  {error}\n    {path}");
        }

        Console.WriteLine();
        Console.WriteLine("Touchpads (0D/05):");
        foreach (var touchpad in all.Where(d => d.IsTouchpad))
            Console.WriteLine("  " + touchpad);

        Console.WriteLine("Pen collections (0D/02):");
        foreach (var device in all.Where(d => d.HasPenCollection))
            Console.WriteLine($"  {device.ProductName} {device.VendorId:X4}:{device.ProductId:X4} path={device.DevicePath}");

        return 0;
    }

    private static IReadOnlyList<HidDeviceInfo> Filter(IReadOnlyList<HidDeviceInfo> devices, string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return devices;

        return devices.Where(d =>
                d.DevicePath.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || d.ProductName.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private static int Descriptor(string[] args)
    {
        var filter = args.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(filter))
            return Usage();

        foreach (var device in Enumerate(filter))
        {
            var descriptor = HidDeviceEnumerator.TryGetReportDescriptor(device.DevicePath);
            Console.WriteLine($"=== {device.ProductName} {device.VendorId:X4}:{device.ProductId:X4} {device.UsagePage:X2}/{device.Usage:X2}");
            Console.WriteLine($"    path={device.DevicePath}");
            if (descriptor is null)
            {
                Console.WriteLine("    descriptor unavailable");
                continue;
            }

            Console.WriteLine($"    bytes={descriptor.Length}");
            Console.WriteLine("    " + Convert.ToHexString(descriptor));
        }

        return 0;
    }

    private static int Pointers()
    {
        Console.WriteLine("Windows pointer devices:");
        var devices = PointerProbe.Devices();
        if (devices.Count == 0)
            Console.WriteLine("  (none)");
        foreach (var device in devices)
            Console.WriteLine("  " + device);

        var (width, height, x, y) = PointerProbe.VirtualScreen();
        Console.WriteLine($"virtual screen {width}x{height} at ({x},{y}); cursor={PointerProbe.Cursor()}");
        return 0;
    }

    private static int VMulti(string[] args)
    {
        var devices = HidDeviceEnumerator.Enumerate();
        var candidates = devices
            .Where(d => d.OutputReportByteLength >= 33 && d.UsagePage == 0xFF00)
            .ToArray();

        Console.WriteLine($"candidate control channels (usage FF00, output>=33): {candidates.Length}");
        foreach (var device in candidates)
        {
            Console.WriteLine(
                $"  {device.VendorId:X4}:{device.ProductId:X4} {device.UsagePage:X2}/{device.Usage:X2} "
                + $"in/out/feat={device.InputReportByteLength}/{device.OutputReportByteLength}/{device.FeatureReportByteLength} "
                + $"\"{device.ProductName}\"");
            Console.WriteLine($"    group={device.DeviceGroupKey}");
            Console.WriteLine($"    path={device.DevicePath}");

            var siblings = devices.Where(d => d.DeviceGroupKey == device.DeviceGroupKey).ToArray();
            foreach (var sibling in siblings)
            {
                Console.WriteLine(
                    $"      sibling {sibling.UsagePage:X2}/{sibling.Usage:X2} in/out/feat="
                    + $"{sibling.InputReportByteLength}/{sibling.OutputReportByteLength}/{sibling.FeatureReportByteLength}");
            }
        }

        return 0;
    }
}







