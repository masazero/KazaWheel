namespace KazaWheel.Core;

/// <summary>
/// Pure decision router for WM_MOUSEWHEEL events.
/// Priority:
/// 1. Speaker icon hover -> master volume adjustment (suppresses original scroll).
/// 2. Tab strip hover (no modifiers) -> switch tabs + activate window (suppresses original scroll).
/// 3. Shift + wheel -> horizontal scroll injection + activate window (suppresses original scroll).
/// 4. Normal wheel -> foreground activation (when inactive) & input control focus.
/// </summary>
public static class WheelRouter
{
    public static WheelDecision Route(WheelInput input, KazaWheelSettings settings, RectInt? volumeHitRect)
    {
        if (settings.IsPaused || input.IsInjected || input.WheelDelta == 0)
        {
            return WheelDecision.PassThrough;
        }

        var noModifiers = !input.IsShiftDown && !input.IsCtrlDown && !input.IsAltDown;

        if (settings.EnableTaskbarVolumeScroll &&
            noModifiers &&
            VolumeHitTestPolicy.IsPointOverVolumeIcon(input.Cursor, volumeHitRect))
        {
            var notches = input.WheelDelta / (float)VolumeStepCalculator.WheelDeltaUnit;
            return new WheelDecision(
                SuppressOriginalWheel: true,
                ActivateWindowHandle: null,
                InjectHorizontalDelta: null,
                VolumeNotches: notches);
        }

        if (!input.IsOverTaskbar && ExclusionPolicy.IsExcluded(input.ProcessName, settings.ExcludedProcesses))
        {
            return WheelDecision.PassThrough;
        }

        nint? activateHandle = null;
        if (settings.EnableActivateOnWheel &&
            !input.IsOverTaskbar &&
            WindowActivationPolicy.ShouldActivate(input.WindowUnderCursor))
        {
            activateHandle = input.WindowUnderCursor!.Handle;
        }

        if (settings.EnableTabSwitchOnWheel &&
            noModifiers &&
            !input.IsOverTaskbar &&
            input.IsOverTabStrip &&
            input.WindowUnderCursor is { Handle: not 0 } tabTarget)
        {
            var shortcut = TabStripPolicy.ResolveShortcut(tabTarget.ClassName, tabTarget.RawChildClassName);
            var direction = TabStripPolicy.ResolveDirection(input.WheelDelta, settings.InvertTabSwitch);

            return new WheelDecision(
                SuppressOriginalWheel: true,
                ActivateWindowHandle: activateHandle,
                InjectHorizontalDelta: null,
                VolumeNotches: null,
                TabSwitch: new TabSwitchCommand(direction, shortcut));
        }

        var shiftOnly = input.IsShiftDown && !input.IsCtrlDown && !input.IsAltDown;
        if (settings.EnableShiftHorizontalScroll && shiftOnly && !input.IsOverTaskbar)
        {
            var strategy = HorizontalScrollPolicy.ResolveStrategy(
                input.WindowUnderCursor?.ClassName,
                input.WindowUnderCursor?.RawChildClassName);
            var horizontalDelta = HorizontalScrollPolicy.ComputeDelta(
                input.WheelDelta,
                strategy,
                settings.InvertHorizontalScroll);

            return new WheelDecision(
                SuppressOriginalWheel: true,
                ActivateWindowHandle: activateHandle,
                InjectHorizontalDelta: horizontalDelta,
                VolumeNotches: null,
                HorizontalStrategy: strategy);
        }

        PointInt? focusPoint = null;
        nint? focusChildHandle = null;
        string? focusChildClass = null;

        if (settings.EnableFocusControlOnWheel &&
            !input.IsOverTaskbar &&
            input.WindowUnderCursor is { Handle: not 0, IsVisible: true, IsCloaked: false, IsDisabled: false, HasNoActivateStyle: false } target &&
            (target.IsForeground || activateHandle.HasValue))
        {
            focusPoint = input.Cursor;
            if (target.RawChildHandle != 0 && target.RawChildHandle != target.Handle)
            {
                focusChildHandle = target.RawChildHandle;
                focusChildClass = target.RawChildClassName;
            }
        }

        if (activateHandle.HasValue || focusPoint.HasValue)
        {
            return new WheelDecision(
                SuppressOriginalWheel: false,
                ActivateWindowHandle: activateHandle,
                InjectHorizontalDelta: null,
                VolumeNotches: null,
                FocusControlAtPoint: focusPoint,
                FocusChildWindowHandle: focusChildHandle,
                FocusChildClassName: focusChildClass);
        }

        return WheelDecision.PassThrough;
    }
}
