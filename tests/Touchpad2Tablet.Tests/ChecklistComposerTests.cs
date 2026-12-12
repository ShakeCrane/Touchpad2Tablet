using System.Linq;
using Touchpad2Tablet.Core.Diagnostics;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The checklist used to be 190 lines of sentences inside the window, so the only way to check a rule was to read it
/// on screen. These walk the rules that used to be untestable.
/// </summary>
public class ChecklistComposerTests
{
    private static ChecklistFacts Healthy() => new()
    {
        SelectedDeviceName = "HID-compliant touch pad",
        DeviceCount = 1,
        BackendIsTablet = false,
        VMultiConnected = true,
        ActivationMode = "Whitelist",
        ActivationModeLabel = "白名单",
        WhitelistCount = 3,
        TipDownOnContact = true,
        SuppressNativeMouseMove = true,
        FilterRunning = true,
        ReceiverAlive = true,
        ServiceActive = true,
        Frames = 100,
        PenWrites = 90,
        TestListening = false,
        OutputLive = true
    };

    private static string[] Texts(ChecklistFacts facts) =>
        ChecklistComposer.Compose(facts).Select(row => row.Text).ToArray();

    [Fact]
    public void AHealthyChainIsSummarisedAsNormal()
    {
        var rows = ChecklistComposer.Compose(Healthy());

        Assert.Equal("链路正常：设备、输出与模式都匹配。", ChecklistComposer.Summary(rows));
    }

    [Fact]
    public void AWrongDeviceIsTheFirstThingSaid()
    {
        var facts = Healthy() with { SelectedDeviceName = null, DeviceCount = 0 };
        var first = ChecklistComposer.Compose(facts).First();

        Assert.Equal(2, first.Level);
        Assert.Contains("Precision Touchpad", first.Text);
    }

    [Fact]
    public void AMissingDriverOutranksTheRest()
    {
        var facts = Healthy() with { BackendIsTablet = true, DriverInstalled = false, VMultiConnected = false };
        var rows = ChecklistComposer.Compose(facts);

        Assert.Contains(rows, row => row.Text.Contains("还没装驱动"));
        Assert.StartsWith("有", ChecklistComposer.Summary(rows));
    }

    [Fact]
    public void PreviewWithoutPenWritesExplainsWhy()
    {
        // multi-touch lifts the pen immediately: the common reason for "frames but no output"
        var facts = Healthy() with { PenWrites = 0, OutputLive = true };
        var rows = ChecklistComposer.Compose(facts);

        Assert.Contains(rows, row => row.Text.Contains("多指"));
    }

    [Fact]
    public void AnEmptyWhitelistIsAProblemNotANote()
    {
        var facts = Healthy() with { WhitelistCount = 0 };
        var rows = ChecklistComposer.Compose(facts);

        var whitelistRow = Assert.Single(rows, row => row.Text.Contains("白名单是空的"));
        Assert.Equal(2, whitelistRow.Level);
    }

    [Fact]
    public void ATinyAreaIsWorthWarnJuxtaposedWithRotation()
    {
        var tiny = ChecklistComposer.Compose(Healthy() with { AreaWidth = 40, AreaHeight = 40 });
        var rotated = ChecklistComposer.Compose(Healthy() with { RotationDegrees = 15 });

        Assert.Contains(tiny, row => row.Text.Contains("只有整块触摸板的"));
        Assert.Contains(rotated, row => row.Text.Contains("已旋转 15°"));
    }

    [Fact]
    public void ACompetingPhysicalTabletIsNamed()
    {
        var facts = Healthy() with { BackendIsTablet = true, TabletRunning = true, ForeignPen = "Wacom Intuos" };
        var rows = ChecklistComposer.Compose(facts);

        Assert.Contains(rows, row => row.Text.Contains("Wacom Intuos"));
    }

    [Fact]
    public void MultiMonitorAllDisplaysIsCalledOutOnlyForThePenBackend()
    {
        var pen = ChecklistComposer.Compose(Healthy() with { MonitorCount = 2 });
        var tablet = ChecklistComposer.Compose(Healthy() with { MonitorCount = 2, BackendIsTablet = true, TabletRunning = true });

        Assert.Contains(pen, row => row.Text.Contains("整个虚拟桌面"));
        Assert.DoesNotContain(tablet, row => row.Text.Contains("整个虚拟桌面"));
    }

    [Fact]
    public void SessionNumbersOnlyAppearOnceThereAreWrites()
    {
        var quiet = Healthy() with { PenWrites = 0, SlowWrites = 0, Frames = 0 };

        Assert.DoesNotContain(Texts(quiet), text => text.Contains("最长间隔"));
        Assert.Contains(Texts(Healthy() with { SlowWrites = 2, PenWrites = 90 }), text => text.Contains("最长间隔"));
    }
}
