namespace KazaWheel.Core;

/// <summary>
/// Pure decision router for WM_MOUSEWHEEL events.
/// Priority:
/// 1. Speaker icon hover -> master volume adjustment (suppresses original scroll).
/// 2. Window under cursor -> foreground activation (when inactive & eligible).
/// 3. Shift + wheel -> horizontal scroll injection (suppresses original vertical scroll).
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

        nint? activateHandle = null;
        if (settings.EnableActivateOnWheel &&
            !input.IsOverTaskbar &&
            WindowActivationPolicy.ShouldActivate(input.WindowUnderCursor))
        {
            activateHandle = input.WindowUnderCursor!.Handle;
        }

        var shiftOnly = input.IsShiftDown && !input.IsCtrlDown && !input.IsAltDown;
        if (settings.EnableShiftHorizontalScroll && shiftOnly && !input.IsOverTaskbar)
        {
            // Standard direction: wheel down (delta < 0) -> scroll right (positive HWHEEL delta).
            var horizontalDelta = settings.InvertHorizontalScroll
                ? input.WheelDelta
                : -input.WheelDelta;

            return new WheelDecision(
                SuppressOriginalWheel: true,
                ActivateWindowHandle: activateHandle,
                InjectHorizontalDelta: horizontalDelta,
                VolumeNotches: null);
        }

        if (activateHandle.HasValue)
        {
            return new WheelDecision(
                SuppressOriginalWheel: false,
                ActivateWindowHandle: activateHandle,
                InjectHorizontalDelta: null,
                VolumeNotches: null);
        }

        return WheelDecision.PassThrough;
    }
}
