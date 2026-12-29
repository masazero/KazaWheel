using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class WheelRouterTests
{
    private static readonly RectInt VolumeRect = new(1750, 1032, 1780, 1080);
    private static readonly WindowCandidate InactiveStoreApp = new(
        Handle: 0x5555,
        ClassName: "ApplicationFrameWindow",
        IsVisible: true,
        IsCloaked: false,
        IsDisabled: false,
        HasNoActivateStyle: false,
        IsForeground: false);

    [Fact]
    public void Route_OverVolumeIcon_AdjustsVolumeAndSuppressesWheel()
    {
        var input = new WheelInput(
            Cursor: new PointInt(1760, 1050),
            WheelDelta: 120,
            IsShiftDown: false,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: true,
            WindowUnderCursor: null);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.Equal(1.0f, decision.VolumeNotches);
        Assert.Null(decision.ActivateWindowHandle);
        Assert.Null(decision.InjectHorizontalDelta);
    }

    [Fact]
    public void Route_ShiftWheelDown_InjectsPositiveHorizontalScrollAndActivatesWindow()
    {
        var input = new WheelInput(
            Cursor: new PointInt(500, 500),
            WheelDelta: -120,
            IsShiftDown: true,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: InactiveStoreApp);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.Equal(120, decision.InjectHorizontalDelta); // Wheel down -> scroll right (+120)
        Assert.Equal((nint)0x5555, decision.ActivateWindowHandle);
        Assert.Null(decision.VolumeNotches);
    }

    [Fact]
    public void Route_ShiftWheelUp_InjectsNegativeHorizontalScroll()
    {
        var input = new WheelInput(
            Cursor: new PointInt(500, 500),
            WheelDelta: 120,
            IsShiftDown: true,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: InactiveStoreApp with { IsForeground = true });

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.Equal(-120, decision.InjectHorizontalDelta); // Wheel up -> scroll left (-120)
        Assert.Null(decision.ActivateWindowHandle);
    }

    [Fact]
    public void Route_NormalWheelOverInactiveStoreApp_ActivatesWithoutSuppressingScroll()
    {
        var input = new WheelInput(
            Cursor: new PointInt(400, 400),
            WheelDelta: -120,
            IsShiftDown: false,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: InactiveStoreApp);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.False(decision.SuppressOriginalWheel);
        Assert.Equal((nint)0x5555, decision.ActivateWindowHandle);
        Assert.Null(decision.InjectHorizontalDelta);
        Assert.Null(decision.VolumeNotches);
    }

    [Fact]
    public void Route_IgnoresInjectedEventsAndPausedState()
    {
        var injected = new WheelInput(
            Cursor: new PointInt(500, 500),
            WheelDelta: -120,
            IsShiftDown: true,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: true,
            IsOverTaskbar: false,
            WindowUnderCursor: InactiveStoreApp);

        var d1 = WheelRouter.Route(injected, new KazaWheelSettings(), VolumeRect);
        Assert.False(d1.SuppressOriginalWheel);
        Assert.Null(d1.ActivateWindowHandle);
        Assert.Null(d1.InjectHorizontalDelta);

        var paused = WheelRouter.Route(injected with { IsInjected = false }, new KazaWheelSettings(IsPaused: true), VolumeRect);
        Assert.False(paused.SuppressOriginalWheel);
        Assert.Null(paused.ActivateWindowHandle);
        Assert.Null(paused.InjectHorizontalDelta);
    }
}
