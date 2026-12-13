using System;
using System.IO;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Two small allocations on the decode path, both per frame: the descriptor was walked three times and a usage
/// buffer was allocated once per contact slot.
/// </summary>
public class DecodeAllocationTests
{
    private static string Source()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "README.md")))
            directory = directory.Parent;

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(directory!.FullName, "src", "Touchpad2Tablet.TouchpadInput",
            "GenericTouchpad.cs"));
    }

    [Fact]
    public void TheDescriptorIsWalkedOncePerReport()
    {
        var source = Source();
        var start = source.IndexOf("public static TouchFrame? Decode(", StringComparison.Ordinal);
        Assert.True(start > 0);

        var body = source[start..source.IndexOf("var report = raw;", start, StringComparison.Ordinal)];

        Assert.Contains("var allSlots = Slots(d).ToList();", body, StringComparison.Ordinal);
        // the second and third walks are gone
        Assert.DoesNotContain("var slotReportIds = Slots(d)", body);
    }

    [Fact]
    public void TheUsageBufferIsAllocatedOncePerReport()
    {
        var source = Source();

        var allocations = source.Split("new ushort[128]").Length - 1;
        Assert.True(allocations <= 1, $"the usage buffer is allocated {allocations} times");
    }
}
