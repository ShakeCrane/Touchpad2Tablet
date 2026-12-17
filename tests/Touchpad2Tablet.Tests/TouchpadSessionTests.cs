using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

public class TouchpadSessionTests
{
    private readonly TouchpadDevice laptop = new() { Handle = 1 };
    private readonly TouchpadDevice external = new() { Handle = 2 };
    private static readonly TouchFrame Empty = new(new(), 0, null);
    private static readonly TouchFrame Contact = new(new() { new TouchPoint(1, 120, 400) }, 1, null);

    [Theory]
    [InlineData("HidUsb", "USB Receiver", TouchpadConnection.Receiver)]
    [InlineData("hidusb", "无线接收器", TouchpadConnection.Receiver)]
    [InlineData("hidi2c", "", TouchpadConnection.I2C)]
    [InlineData("HidUsb", "USB Precision Touchpad", TouchpadConnection.Usb)]
    [InlineData("", "", TouchpadConnection.Unknown)]
    public void ClassifyByParentWithoutGuessingFromVendor(string service, string name, TouchpadConnection expected)
        => Assert.Equal(expected, TouchpadBus.Classify(service, name));

    [Fact]
    public void OnlyRealContactsSelectAndTheWinnerKeepsTheWholeStroke()
    {
        var session = new TouchpadSession(laptop, new[] { laptop, external });
        Assert.Null(session.Resolve(9));
        Assert.False(session.Accept(external, Empty, true));
        Assert.True(session.Accept(laptop, Empty, true));
        Assert.Same(external, session.Resolve(2));
        Assert.True(session.Accept(external, Contact, true));
        Assert.Same(external, session.Active);
        Assert.Null(session.Resolve(1));
        Assert.False(session.Accept(laptop, Contact, true));
        Assert.True(session.Accept(external, Empty, true));
        Assert.Null(session.Resolve(1));
        Assert.False(session.Remove(1));
        Assert.True(session.Remove(2));
        Assert.Null(session.Resolve(2));
    }

    [Fact]
    public void ManualSelectionAndUnknownDevicesCannotBeOverridden()
    {
        var session = new TouchpadSession(laptop);
        Assert.Null(session.Resolve(2));
        Assert.False(session.Accept(external, Contact, true));
        Assert.Same(laptop, session.Active);
        var auto = new TouchpadSession(laptop, new[] { external });
        Assert.False(auto.Accept(new TouchpadDevice { Handle = 2 }, Contact, true));
        Assert.False(auto.Remove(2));
        Assert.Null(auto.Resolve(2));
        Assert.False(auto.Accept(external, Contact, true));
    }

    [Fact]
    public void PausedContactsDoNotSelectASourceAndNewSessionsMayChooseAgain()
    {
        var session = new TouchpadSession(laptop, new[] { external });
        Assert.False(session.Accept(external, Contact, false));
        session.Accept(laptop, Contact, false);
        Assert.True(session.Accept(external, Contact, true));
        var next = new TouchpadSession(external, new[] { laptop });
        Assert.True(next.Accept(laptop, Contact, true));
        Assert.Same(laptop, next.Active);
        Assert.Null(next.Resolve(2));
    }

    [Theory]
    [InlineData(true, "ok", 1)]
    [InlineData(false, "ok", 0)]
    [InlineData(true, "unsupported", 0)]
    public void ReceiverVisibleBeforeLaptopDoesNotOverrideManualChoiceOrRealContacts(
        bool automatic, string status, int expected)
    {
        external.Connection = TouchpadConnection.Receiver;
        external.Path = "receiver";
        external.Signature = "radio";
        laptop.Connection = TouchpadConnection.I2C;
        laptop.Path = "integrated";
        laptop.DescriptorStatus = status;
        Assert.Equal(-1, TouchpadSelection.Choose([], null, null, automatic));
        Assert.Equal(0, TouchpadSelection.Choose([external], null, null, automatic));
        List<TouchpadDevice> both = [external, laptop];
        int index = TouchpadSelection.Choose(both, external.Path, external.Signature, automatic);
        Assert.Equal(expected, index);
        Assert.Equal(1 - expected, TouchpadSelection.Choose([laptop, external], "old-port", "radio", automatic));

        var session = new TouchpadSession(both[index], automatic ? both : null);
        Assert.True(session.Accept(external, Contact, true));
        Assert.Same(external, session.Active);
        Assert.False(session.Accept(laptop, Contact, true));
    }

    [Fact]
    public void SavedDirectUsbPadSurvivesIntegratedArrival()
    {
        external.Connection = TouchpadConnection.Usb;
        external.Path = "usb";
        laptop.Connection = TouchpadConnection.I2C;
        laptop.DescriptorStatus = "ok";
        Assert.Equal(1, TouchpadSelection.Choose([laptop, external], "usb", null, true));
    }
}
