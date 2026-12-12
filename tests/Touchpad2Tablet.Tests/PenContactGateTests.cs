using System.Collections.Generic;
using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// Brushing the pad with a second finger lifts the pen (by design), but the pen then used to press again on
/// whichever finger remained - an extra click in touch-clicks mode, a jump in move-only mode. The gate decides
/// which finger the pen is allowed back onto; these tests pin that.
/// </summary>
public class PenContactGateTests
{
    private static readonly uint[] None = [];
    private static readonly uint[] Finger1 = [1];
    private static readonly uint[] Finger2 = [2];
    private static readonly uint[] TwoFingers = [1, 2];

    [Fact]
    public void TheFirstContactBindsAndPresses()
    {
        Assert.Equal(PenContactAction.Press, PenContactGate.Decide(null, Finger1, afterMultiTouch: false));
    }

    [Fact]
    public void TheSameFingerKeepsPressing()
    {
        Assert.Equal(PenContactAction.Press, PenContactGate.Decide(1, Finger1, afterMultiTouch: false));
    }

    [Fact]
    public void ADifferentFingerOnlyHovers()
    {
        // this is the bug the gate exists for: same frame type, different finger
        Assert.Equal(PenContactAction.Hover, PenContactGate.Decide(1, Finger2, afterMultiTouch: false));
    }

    [Fact]
    public void AfterAMultiTouchFrameNothingPressesUntilAFreshContact()
    {
        // a second finger arrived, then left; the remaining finger must not take over the pen
        Assert.Equal(PenContactAction.Hover, PenContactGate.Decide(1, Finger1, afterMultiTouch: true));
        Assert.Equal(PenContactAction.Hover, PenContactGate.Decide(null, Finger1, afterMultiTouch: true));
    }

    [Fact]
    public void NoContactMeansLift()
    {
        Assert.Equal(PenContactAction.Lift, PenContactGate.Decide(1, None, afterMultiTouch: false));
    }

    [Fact]
    public void TwoContactsLiftThePen()
    {
        Assert.Equal(PenContactAction.Lift, PenContactGate.Decide(1, TwoFingers, afterMultiTouch: false));
    }
}
