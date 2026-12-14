using System;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// The hot-plug recovery loop used to be an inline condition inside the window, so nothing could check that the
/// throttle never fires early or that a device is matched on its exact path.
/// </summary>
public class DeviceRecoveryTests
{
    [Fact]
    public void ReceiverAloneDoesNotRecoverAnUnpluggedPad()
    {
        Assert.False(DeviceRecovery.CanRecover("receiver", "pad", true, true));
        Assert.True(DeviceRecovery.CanRecover("pad", "pad", true, false));
        Assert.True(DeviceRecovery.CanRecover("receiver", "receiver", false, true));
        Assert.False(DeviceRecovery.CanRecover("another-pad", "pad", false, false));
        Assert.True(DeviceRecovery.CanRecover("another-pad", "pad", true, false));
    }

    [Fact]
    public void NothingHappensWhileTheDeviceIsStillThere()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        Assert.False(DeviceRecovery.Due(deviceRemoved: false, now, now.AddMinutes(-1)));
    }

    [Fact]
    public void AnAttemptIsDueOnceTheIntervalHasPassed()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);

        Assert.True(DeviceRecovery.Due(deviceRemoved: true, now, now.AddSeconds(-1)));
    }

    [Fact]
    public void TheThrottleNeverFiresEarly()
    {
        var now = new DateTime(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
        var nextAttempt = now.Add(DeviceRecovery.RetryInterval);

        // one tick before the interval is up it must stay quiet, otherwise the loop would enumerate constantly
        Assert.False(DeviceRecovery.Due(deviceRemoved: true, nextAttempt.AddMilliseconds(-1), nextAttempt));
        Assert.True(DeviceRecovery.Due(deviceRemoved: true, nextAttempt, nextAttempt));
    }

    [Fact]
    public void AReappearingDeviceMustBeTheSamePath()
    {
        const string selected = @"\\?\hid#vid_27c6&pid_0f9a#7&1234&0&0000";

        Assert.True(DeviceRecovery.Matches(selected, selected));
        Assert.True(DeviceRecovery.Matches(selected.ToUpperInvariant(), selected));

        // same vendor and product, different collection: must not be adopted silently
        Assert.False(DeviceRecovery.Matches(@"\\?\hid#vid_27c6&pid_0f9a#7&9999&0&0000", selected));
        Assert.False(DeviceRecovery.Matches(null, selected));
        Assert.False(DeviceRecovery.Matches(selected, null));
        Assert.False(DeviceRecovery.Matches("   ", selected));
    }
}
