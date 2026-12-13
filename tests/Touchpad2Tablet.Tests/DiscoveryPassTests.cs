using System.Linq;
using System.Threading.Tasks;
using AsusTouchpad;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Two enumerations can overlap: the reconnect probe runs on the thread pool while the window refreshes devices. They
/// used to clear and increment the same static counters, so a report could claim "0 devices rejected" while another
/// pass had just rejected several.
/// </summary>
public class DiscoveryPassTests
{
    [Fact]
    public void APassAccumulatesItsOwnNumbers()
    {
        TouchpadDiscovery.Reset();
        var pass = TouchpadDiscovery.CurrentPass;

        pass.RawDevices = 30;
        pass.HidDevices = 24;
        pass.Accepted = 2;

        TouchpadDiscovery.Publish(pass);

        Assert.Equal(30, TouchpadDiscovery.RawDevices);
        Assert.Equal(24, TouchpadDiscovery.HidDevices);
        Assert.Equal(2, TouchpadDiscovery.Accepted);
    }

    [Fact]
    public void TwoPassesDoNotShareNumbers()
    {
        TouchpadDiscovery.Reset();
        var first = TouchpadDiscovery.CurrentPass;
        first.RawDevices = 10;

        // a second pass on the same thread starts from zero rather than from the first one's total
        TouchpadDiscovery.Reset();
        var second = TouchpadDiscovery.CurrentPass;

        Assert.NotSame(first, second);
        Assert.Equal(0, second.RawDevices);
        Assert.Equal(10, first.RawDevices);
    }

    [Fact]
    public async Task AConcurrentPassCannotZeroThePublishedNumbers()
    {
        TouchpadDiscovery.Reset();
        TouchpadDiscovery.CurrentPass.RawDevices = 30;
        TouchpadDiscovery.CurrentPass.Accepted = 2;
        TouchpadDiscovery.Publish(TouchpadDiscovery.CurrentPass);

        // A real second thread does the whole thing: it resets, counts in its own pass and publishes only at the end.
        // The published numbers must be either the first set or the second - never a half-cleared mixture.
        await Task.Run(() =>
        {
            TouchpadDiscovery.Reset();
            TouchpadDiscovery.CurrentPass.RawDevices = 7;
            TouchpadDiscovery.CurrentPass.Accepted = 1;
            TouchpadDiscovery.Publish(TouchpadDiscovery.CurrentPass);
        });

        var raw = TouchpadDiscovery.RawDevices;
        var accepted = TouchpadDiscovery.Accepted;

        // Either set is fine; a mixture (raw from one pass, accepted from the other) is not.
        var first = raw == 30 && accepted == 2;
        var second = raw == 7 && accepted == 1;

        Assert.True(first || second, $"published numbers came from two different passes: raw={raw}, accepted={accepted}");
    }

    [Fact]
    public void RejectionsStillLandInTheSharedList()
    {
        TouchpadDiscovery.Reset();
        TouchpadDiscovery.Reject(0x1234, 0x5678, 0x0D, 0x05, "test reason");

        lock (TouchpadDiscovery.Rejected)
        {
            Assert.Contains(TouchpadDiscovery.Rejected, entry => entry.Reason == "test reason");
        }
    }
}
