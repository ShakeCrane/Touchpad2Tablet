using Touchpad2Tablet.Core.Input;
using Xunit;

namespace Touchpad2Tablet.Tests;

/// <summary>
/// These tests pin the exact decision the global mouse filter makes. The rules were derived from
/// measurement on this machine (docs/VIRTUAL-PEN-PROTOCOL.md §9): a window that consumes
/// WM_POINTER receives no promoted legacy mouse messages at all, so button filtering is only ever
/// a safety net for edge cases and must never touch a real mouse.
/// </summary>
public class MouseGatePolicyTests
{
    private const long Promotion = MouseGatePolicy.PointerPromotionSignature;

    private static MouseGateInput Input(
        MouseGateMessage message,
        int x = 500,
        int y = 400,
        long extraInfo = 0,
        bool injected = false,
        bool penInContact = true,
        int penX = 500,
        int penY = 400,
        bool penOnly = false) =>
        new(message, x, y, extraInfo, injected, penInContact, penX, penY, penOnly, 3);

    [Fact]
    public void SignatureRecognisesPromotedPointerMessages()
    {
        Assert.True(MouseGatePolicy.IsPromotedPointer(Promotion));
        Assert.True(MouseGatePolicy.IsPromotedPointer(Promotion | 0x80));
        Assert.False(MouseGatePolicy.IsPromotedPointer(0));
        Assert.False(MouseGatePolicy.IsPromotedPointer(0xFF515800));
    }

    [Fact]
    public void NothingIsFilteredWhileThePenIsNotInContact()
    {
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.Move, x: 900, y: 900, penInContact: false)));
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonDown, extraInfo: Promotion, penInContact: false, penOnly: true)));
    }

    [Fact]
    public void InjectedEventsAreNeverTouched()
    {
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.Move, x: 900, y: 900, injected: true)));
    }

    [Fact]
    public void ThePenOwnMovementAlwaysReachesTheApplication()
    {
        Assert.False(MouseGatePolicy.ShouldSuppress(Input(MouseGateMessage.Move)));
        Assert.False(MouseGatePolicy.ShouldSuppress(Input(MouseGateMessage.Move, x: 503, y: 402)));
    }

    [Fact]
    public void NativeMovementAwayFromThePenIsFiltered()
    {
        Assert.True(MouseGatePolicy.ShouldSuppress(Input(MouseGateMessage.Move, x: 520, y: 400)));
    }

    [Fact]
    public void RealMouseButtonsAreNeverSwallowed()
    {
        // Same position as the pen, pen-only application: a physical mouse click must still work.
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonDown, extraInfo: 0, penOnly: true)));
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonUp, extraInfo: 0, penOnly: true)));
    }

    [Fact]
    public void PromotedButtonsAreKeptForLegacyApplications()
    {
        // osu!stable builds its clicks out of exactly these promoted events.
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonDown, extraInfo: Promotion, penOnly: false)));
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonUp, extraInfo: Promotion, penOnly: false)));
    }

    [Fact]
    public void PromotedButtonsAreSwallowedForPenAwareApplications()
    {
        Assert.True(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonDown, extraInfo: Promotion, penOnly: true)));
        Assert.True(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonUp, extraInfo: Promotion, penOnly: true)));
    }

    [Fact]
    public void PromotedButtonsAwayFromThePenPositionAreKept()
    {
        Assert.False(MouseGatePolicy.ShouldSuppress(
            Input(MouseGateMessage.LeftButtonDown, x: 900, y: 900, extraInfo: Promotion, penOnly: true)));
    }
}

public class PenClickControllerTests
{
    [Fact]
    public void MoveOnlyNeverPressesTheTip()
    {
        var controller = new PenClickController { Mode = PenClickMode.MoveOnly };
        Assert.False(controller.OnFrame(0.1, 0.1, 0));
        Assert.False(controller.OnFrame(0.9, 0.8, 10));
        Assert.True(controller.TryEndContact(out var x, out var y));
        Assert.Equal(0.9, x, 6);
        Assert.Equal(0.8, y, 6);
    }

    [Fact]
    public void ContactClicksPressesWhileTheFingerIsDown()
    {
        var controller = new PenClickController { Mode = PenClickMode.ContactClicks };
        Assert.True(controller.OnFrame(0.1, 0.1, 0));
        Assert.True(controller.OnFrame(0.5, 0.5, 10));
    }

    [Fact]
    public void EndingAContactWithoutOneIsHarmless()
    {
        var controller = new PenClickController();
        Assert.False(controller.TryEndContact(out _, out _));
    }

    [Fact]
    public void ContactEndReportsTheLastPosition()
    {
        var controller = new PenClickController { Mode = PenClickMode.ContactClicks };
        controller.OnFrame(0.25, 0.75, 0);
        controller.OnFrame(0.30, 0.70, 10);
        Assert.True(controller.TryEndContact(out var x, out var y));
        Assert.Equal(0.30, x, 6);
        Assert.Equal(0.70, y, 6);
        Assert.False(controller.InContact);
    }
}
