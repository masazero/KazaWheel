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

    [Fact]
    public void Route_ShiftWheelOverExcel_UsesExcelCtrlShiftWheelStrategy()
    {
        var excelWindow = new WindowCandidate(
            Handle: 0x7777,
            ClassName: "XLMAIN",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: true,
            RawChildHandle: 0x7778,
            RawChildClassName: "EXCEL7");

        var input = new WheelInput(
            Cursor: new PointInt(600, 400),
            WheelDelta: -120,
            IsShiftDown: true,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: excelWindow);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.Equal(HorizontalScrollStrategy.ExcelCtrlShiftWheel, decision.HorizontalStrategy);
        Assert.Equal(-120, decision.InjectHorizontalDelta);
    }

    [Fact]
    public void Route_NormalWheelOverActiveWindowInputField_RequestsControlFocusWithoutSuppressingScroll()
    {
        var activeExcel = new WindowCandidate(
            Handle: 0x7777,
            ClassName: "XLMAIN",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: true,
            RawChildHandle: 0x7779,
            RawChildClassName: "EXCEL<");

        var input = new WheelInput(
            Cursor: new PointInt(320, 65),
            WheelDelta: -120,
            IsShiftDown: false,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: activeExcel);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.False(decision.SuppressOriginalWheel);
        Assert.Null(decision.ActivateWindowHandle);
        Assert.Equal(new PointInt(320, 65), decision.FocusControlAtPoint);
        Assert.Equal((nint)0x7779, decision.FocusChildWindowHandle);
    }

    [Fact]
    public void Route_WheelOverChromeTabStrip_SwitchesTabWithCtrlPageDownAndSuppressesWheel()
    {
        var chrome = new WindowCandidate(
            Handle: 0x8888,
            ClassName: "Chrome_WidgetWin_1",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: true);

        var input = new WheelInput(
            Cursor: new PointInt(240, 20),
            WheelDelta: -120,
            IsShiftDown: false,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: chrome,
            IsOverTabStrip: true);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.NotNull(decision.TabSwitch);
        Assert.Equal(TabSwitchDirection.Next, decision.TabSwitch!.Direction);
        Assert.Equal(TabSwitchShortcut.CtrlPageUpDown, decision.TabSwitch.Shortcut);
        Assert.Null(decision.FocusControlAtPoint);
    }

    [Fact]
    public void Route_WheelUpOverInactiveExplorerTabStrip_ActivatesAndSwitchesPreviousWithCtrlTab()
    {
        var explorer = new WindowCandidate(
            Handle: 0x9999,
            ClassName: "CabinetWClass",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: false);

        var input = new WheelInput(
            Cursor: new PointInt(180, 18),
            WheelDelta: 120,
            IsShiftDown: false,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: explorer,
            IsOverTabStrip: true);

        var decision = WheelRouter.Route(input, new KazaWheelSettings(), VolumeRect);

        Assert.True(decision.SuppressOriginalWheel);
        Assert.Equal((nint)0x9999, decision.ActivateWindowHandle);
        Assert.NotNull(decision.TabSwitch);
        Assert.Equal(TabSwitchDirection.Previous, decision.TabSwitch!.Direction);
        Assert.Equal(TabSwitchShortcut.CtrlTab, decision.TabSwitch.Shortcut);
    }

    [Fact]
    public void Route_ExcludedProcess_PassesThroughWheelWithoutActivationOrHorizontalScroll()
    {
        var settings = new KazaWheelSettings(ExcludedProcesses: ["mstsc.exe"]);
        var input = new WheelInput(
            Cursor: new PointInt(500, 500),
            WheelDelta: -120,
            IsShiftDown: true,
            IsCtrlDown: false,
            IsAltDown: false,
            IsInjected: false,
            IsOverTaskbar: false,
            WindowUnderCursor: InactiveStoreApp,
            IsOverTabStrip: true,
            ProcessName: "mstsc.exe");

        var decision = WheelRouter.Route(input, settings, VolumeRect);

        Assert.False(decision.SuppressOriginalWheel);
        Assert.Null(decision.ActivateWindowHandle);
        Assert.Null(decision.InjectHorizontalDelta);
        Assert.Null(decision.TabSwitch);
        Assert.Null(decision.FocusControlAtPoint);
    }
}
