using AsusTouchpad;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace Touchpad2Tablet.App;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Any(arg => arg.Equals("--probe", StringComparison.OrdinalIgnoreCase)))
        {
            RunDeviceProbe();
            Shutdown();
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    private static void RunDeviceProbe()
    {
        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Touchpad2Tablet", "Reports");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "device-probe.json");
        List<TouchpadDevice> devices = new();

        try
        {
            devices = TouchpadNative.Enumerate();
            var report = new
            {
                status = "ok",
                detectedCount = devices.Count,
                devices = devices.Select(device => new
                {
                    name = device.Name,
                    vendorId = $"0x{device.Vendor:X4}",
                    productId = $"0x{device.Product:X4}",
                    inputReportLength = device.InputLength,
                    widthMm = device.Width,
                    heightMm = device.Height,
                    axes = device.Axes
                }).ToArray()
            };
            File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(new { status = "error", error = ex.ToString() },
                new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (var device in devices)
                device.Dispose();
        }
    }
}
