using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Inspects windows under the cursor and reliably activates them on Windows 11,
/// including UWP Store apps (ApplicationFrameWindow + CoreWindow) and WinUI 3 apps.
/// </summary>
internal sealed class WindowActivator
{
    public (bool IsOverTaskbar, WindowCandidate? Candidate) InspectWindowUnderCursor(PointInt cursor)
    {
        var rawHwnd = Win32Native.WindowFromPoint(new Win32Native.POINT { X = cursor.X, Y = cursor.Y });
        if (rawHwnd == 0)
        {
            return (false, null);
        }

        var rootHwnd = Win32Native.GetAncestor(rawHwnd, Win32Native.GA_ROOT);
        if (rootHwnd == 0)
        {
            rootHwnd = rawHwnd;
        }

        var rootClass = Win32Native.GetWindowClassName(rootHwnd);
        var isOverTaskbar =
            string.Equals(rootClass, "Shell_TrayWnd", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rootClass, "Shell_SecondaryTrayWnd", StringComparison.OrdinalIgnoreCase);

        if (isOverTaskbar)
        {
            return (true, null);
        }

        // If the window currently owns an active modal popup, target the popup instead of the disabled owner.
        var targetHwnd = rootHwnd;
        var targetClass = rootClass;
        var popupHwnd = Win32Native.GetLastActivePopup(rootHwnd);
        if (popupHwnd != 0 && popupHwnd != rootHwnd && Win32Native.IsWindowVisible(popupHwnd))
        {
            targetHwnd = popupHwnd;
            targetClass = Win32Native.GetWindowClassName(popupHwnd);
        }

        var style = Win32Native.GetWindowLongPtr(targetHwnd, Win32Native.GWL_STYLE);
        var exStyle = Win32Native.GetWindowLongPtr(targetHwnd, Win32Native.GWL_EXSTYLE);

        var candidate = new WindowCandidate(
            Handle: targetHwnd,
            ClassName: targetClass,
            IsVisible: Win32Native.IsWindowVisible(targetHwnd),
            IsCloaked: Win32Native.IsWindowCloaked(targetHwnd),
            IsDisabled: (style & Win32Native.WS_DISABLED) != 0,
            HasNoActivateStyle: (exStyle & Win32Native.WS_EX_NOACTIVATE) != 0,
            IsForeground: IsAlreadyForeground(targetHwnd));

        return (false, candidate);
    }

    public void ActivateWindow(nint targetHwnd)
    {
        if (targetHwnd == 0 || IsAlreadyForeground(targetHwnd))
        {
            return;
        }

        Win32Native.AllowSetForegroundWindow(Win32Native.ASFW_ANY);

        // Attempt 1: direct SetForegroundWindow (fast path).
        Win32Native.SetForegroundWindow(targetHwnd);
        if (IsAlreadyForeground(targetHwnd))
        {
            return;
        }

        // Attempt 2: AttachThreadInput bridge across foreground thread and target thread.
        var fgHwnd = Win32Native.GetForegroundWindow();
        var fgTid = fgHwnd != 0 ? Win32Native.GetWindowThreadProcessId(fgHwnd, out _) : 0;
        var targetTid = Win32Native.GetWindowThreadProcessId(targetHwnd, out _);
        var currentTid = Win32Native.GetCurrentThreadId();

        // For UWP Store apps hosted in ApplicationFrameWindow, the UI input thread often lives in CoreWindow.
        var coreHwnd = Win32Native.FindWindowEx(targetHwnd, 0, "Windows.UI.Core.CoreWindow", null);
        var coreTid = coreHwnd != 0 ? Win32Native.GetWindowThreadProcessId(coreHwnd, out _) : 0;

        var attachedFg = false;
        var attachedTarget = false;
        var attachedCore = false;

        try
        {
            if (fgTid != 0 && fgTid != currentTid)
            {
                attachedFg = Win32Native.AttachThreadInput(currentTid, fgTid, true);
            }

            if (targetTid != 0 && targetTid != currentTid && targetTid != fgTid)
            {
                attachedTarget = Win32Native.AttachThreadInput(currentTid, targetTid, true);
            }

            if (coreTid != 0 && coreTid != currentTid && coreTid != fgTid && coreTid != targetTid)
            {
                attachedCore = Win32Native.AttachThreadInput(currentTid, coreTid, true);
            }

            Win32Native.BringWindowToTop(targetHwnd);
            Win32Native.SetForegroundWindow(targetHwnd);
        }
        finally
        {
            if (attachedCore)
            {
                Win32Native.AttachThreadInput(currentTid, coreTid, false);
            }

            if (attachedTarget)
            {
                Win32Native.AttachThreadInput(currentTid, targetTid, false);
            }

            if (attachedFg)
            {
                Win32Native.AttachThreadInput(currentTid, fgTid, false);
            }
        }

        if (IsAlreadyForeground(targetHwnd))
        {
            return;
        }

        // Attempt 3: shell-assisted Alt+Tab style activation (reliable for stubborn UWP / Store apps on Win11).
        Win32Native.SwitchToThisWindow(targetHwnd, fAltTab: true);
    }

    private static bool IsAlreadyForeground(nint targetHwnd)
    {
        var fg = Win32Native.GetForegroundWindow();
        if (fg == 0)
        {
            return false;
        }

        if (fg == targetHwnd)
        {
            return true;
        }

        // Some UWP hosts report the child CoreWindow or an owned sub-window as foreground.
        return Win32Native.GetAncestor(fg, Win32Native.GA_ROOT) == targetHwnd;
    }
}
