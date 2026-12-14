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
}
