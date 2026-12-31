using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class MouseButtonRouterTests
{
    private static readonly RectInt VolumeRect = new(1750, 1032, 1780, 1080);

    [Fact]
    public void RouteMiddleClick_OverVolumeIconWithoutModifiers_TogglesMuteAndSuppresses()
    {
        var decision = MouseButtonRouter.RouteMiddleClick(
            new PointInt(1760, 1050),
            isShiftDown: false,
            isCtrlDown: false,
            isAltDown: false,
            new KazaWheelSettings(),
            VolumeRect);

        Assert.True(decision.SuppressClick);
        Assert.True(decision.ToggleMasterMute);
        Assert.Null(decision.ToggleTopMostWindowHandle);
    }

    [Fact]
    public void RouteMiddleClick_OutsideVolumeIconOrPausedOrDisabled_PassesThrough()
    {
        var outside = MouseButtonRouter.RouteMiddleClick(new PointInt(500, 500), false, false, false, new KazaWheelSettings(), VolumeRect);
        Assert.False(outside.SuppressClick);
        Assert.False(outside.ToggleMasterMute);

        var disabled = MouseButtonRouter.RouteMiddleClick(new PointInt(1760, 1050), false, false, false, new KazaWheelSettings(EnableTaskbarMiddleClickMute: false), VolumeRect);
        Assert.False(disabled.SuppressClick);

        var paused = MouseButtonRouter.RouteMiddleClick(new PointInt(1760, 1050), false, false, false, new KazaWheelSettings(IsPaused: true), VolumeRect);
        Assert.False(paused.SuppressClick);
    }

    [Fact]
    public void RouteShiftLeftClickOnTitleBar_TogglesTopMostForEligibleAppWindow()
    {
        var appWindow = new WindowCandidate(
            Handle: 0x3333,
            ClassName: "Notepad",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: true);

        var decision = MouseButtonRouter.RouteShiftLeftClickOnTitleBar(
            appWindow,
            isShiftOnly: true,
            isOnCaption: true,
            isExcludedApp: false,
            new KazaWheelSettings());

        Assert.True(decision.SuppressClick);
        Assert.Equal((nint)0x3333, decision.ToggleTopMostWindowHandle);
    }

    [Fact]
    public void RouteShiftLeftClickOnTitleBar_SkipsExcludedAppOrShellOrNonCaption()
    {
        var appWindow = new WindowCandidate(0x3333, "Notepad", true, false, false, false, true);
        var taskbar = new WindowCandidate(0x4444, "Shell_TrayWnd", true, false, false, false, false);

        Assert.False(MouseButtonRouter.RouteShiftLeftClickOnTitleBar(appWindow, true, isOnCaption: false, false, new KazaWheelSettings()).SuppressClick);
        Assert.False(MouseButtonRouter.RouteShiftLeftClickOnTitleBar(appWindow, true, isOnCaption: true, isExcludedApp: true, new KazaWheelSettings()).SuppressClick);
        Assert.False(MouseButtonRouter.RouteShiftLeftClickOnTitleBar(taskbar, true, isOnCaption: true, false, new KazaWheelSettings()).SuppressClick);
        Assert.False(MouseButtonRouter.RouteShiftLeftClickOnTitleBar(appWindow, isShiftOnly: false, isOnCaption: true, false, new KazaWheelSettings()).SuppressClick);
    }
}
