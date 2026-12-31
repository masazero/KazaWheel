namespace KazaWheel.Core;

/// <summary>
/// Pure router for non-wheel mouse button actions:
/// 1. Middle-click over Windows 11 taskbar speaker icon -> toggle master mute.
/// 2. Shift + left-click on an eligible app window's title bar (HTCAPTION) -> toggle Always-on-Top.
/// </summary>
public static class MouseButtonRouter
{
    public static MouseButtonDecision RouteMiddleClick(
        PointInt cursor,
        bool isShiftDown,
        bool isCtrlDown,
        bool isAltDown,
        KazaWheelSettings settings,
        RectInt? volumeHitRect)
    {
        if (settings.IsPaused ||
            !settings.EnableTaskbarMiddleClickMute ||
            isShiftDown || isCtrlDown || isAltDown)
        {
            return MouseButtonDecision.PassThrough;
        }

        if (VolumeHitTestPolicy.IsPointOverVolumeIcon(cursor, volumeHitRect))
        {
            return new MouseButtonDecision(SuppressClick: true, ToggleMasterMute: true);
        }

        return MouseButtonDecision.PassThrough;
    }

    public static MouseButtonDecision RouteShiftLeftClickOnTitleBar(
        WindowCandidate? targetWindow,
        bool isShiftOnly,
        bool isOnCaption,
        bool isExcludedApp,
        KazaWheelSettings settings)
    {
        if (settings.IsPaused ||
            !settings.EnableTitleBarShiftClickTopMost ||
            !isShiftOnly ||
            !isOnCaption ||
            isExcludedApp ||
            targetWindow is null)
        {
            return MouseButtonDecision.PassThrough;
        }

        // Reuse WindowActivationPolicy's eligibility rules (ignoring IsForeground because
        // both active and inactive app windows can be pinned Always-on-Top).
        var eligibilityCheck = targetWindow with { IsForeground = false };
        if (!WindowActivationPolicy.ShouldActivate(eligibilityCheck))
        {
            return MouseButtonDecision.PassThrough;
        }

        return new MouseButtonDecision(
            SuppressClick: true,
            ToggleTopMostWindowHandle: targetWindow.Handle);
    }
}
