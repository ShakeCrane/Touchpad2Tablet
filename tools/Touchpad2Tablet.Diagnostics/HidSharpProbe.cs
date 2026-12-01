using HidSharp;

namespace Touchpad2Tablet.Diagnostics;

/// <summary>
/// Prints what OpenTabletDriver would see, because OTD reads devices through HidSharp and matches on
/// exactly these numbers. A device whose values do not equal the configuration's InputReportLength
/// is silently ignored by the game, so this is the decisive check for tablet recognition.
/// </summary>
internal static class HidSharpProbe
{
    public static int Run(string[] args)
    {
        var filter = args.FirstOrDefault() ?? string.Empty;
        var found = 0;

        foreach (var device in DeviceList.Local.GetHidDevices())
        {
            var product = SafeGet(device, d => d.GetProductName());
            var manufacturer = SafeGet(device, d => d.GetManufacturer());
            var path = device.DevicePath;

            if (filter.Length > 0
                && !path.Contains(filter, StringComparison.OrdinalIgnoreCase)
                && !product.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            found++;
            Console.WriteLine($"{device.VendorID:X4}:{device.ProductID:X4} {manufacturer} | {product}");
            Console.WriteLine($"    path={path}");
            Console.WriteLine($"    maxIn={SafeGet(device, d => d.GetMaxInputReportLength())} "
                + $"maxOut={SafeGet(device, d => d.GetMaxOutputReportLength())} "
                + $"maxFeature={SafeGet(device, d => d.GetMaxFeatureReportLength())} "
                + $"canOpen={device.TryOpen(out var probeStream) && CloseQuietly(probeStream)}");
        }

        if (found == 0)
        {
            Console.WriteLine($"no HID device matched '{filter}'");
            return 1;
        }

        return 0;
    }

    private static string SafeGet(HidDevice device, Func<HidDevice, string> get)
    {
        try
        {
            return get(device) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static int SafeGet(HidDevice device, Func<HidDevice, int> get)
    {
        try
        {
            return get(device);
        }
        catch
        {
            return -1;
        }
    }

    /// <summary>Disposes a probe stream; TryOpen must not leave the device held open.</summary>
    private static bool CloseQuietly(IDisposable? stream)
    {
        try { stream?.Dispose(); } catch { }
        return true;
    }
}
