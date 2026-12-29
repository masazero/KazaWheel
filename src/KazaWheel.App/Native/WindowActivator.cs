using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Inspects windows under the cursor, reliably activates top-level windows on Windows 11
/// (including UWP Store apps and WinUI 3 apps) without triggering Office Alt KeyTips,
/// and focuses input fields / scrollable panes under the cursor via UI Automation + Win32 SetFocus.
/// </summary>
internal sealed class WindowActivator
{
    private PointInt _lastFocusPoint;
    private long _lastFocusTimestampMs;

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

        var rawChildClass = rawHwnd != targetHwnd ? Win32Native.GetWindowClassName(rawHwnd) : string.Empty;
        var style = Win32Native.GetWindowLongPtr(targetHwnd, Win32Native.GWL_STYLE);
        var exStyle = Win32Native.GetWindowLongPtr(targetHwnd, Win32Native.GWL_EXSTYLE);

        var candidate = new WindowCandidate(
            Handle: targetHwnd,
            ClassName: targetClass,
            IsVisible: Win32Native.IsWindowVisible(targetHwnd),
            IsCloaked: Win32Native.IsWindowCloaked(targetHwnd),
            IsDisabled: (style & Win32Native.WS_DISABLED) != 0,
            HasNoActivateStyle: (exStyle & Win32Native.WS_EX_NOACTIVATE) != 0,
            IsForeground: IsAlreadyForeground(targetHwnd),
            RawChildHandle: rawHwnd,
            RawChildClassName: rawChildClass);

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

        // Attempt 3: SwitchToThisWindow with fAltTab=false (fAltTab=true triggers Alt KeyTips in Office/Excel).
        Win32Native.SwitchToThisWindow(targetHwnd, fAltTab: false);
    }

    public void FocusControlUnderCursor(PointInt cursor, nint? childHwnd, string? childClassName)
    {
        var nowMs = Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;
        if (ControlFocusPolicy.ShouldSkipThrottledFocus(cursor, _lastFocusPoint, nowMs - _lastFocusTimestampMs))
        {
            return;
        }

        _lastFocusPoint = cursor;
        _lastFocusTimestampMs = nowMs;

        // First try UI Automation to focus modern non-HWND input fields (Excel Search/Formula Bar, Chrome inputs, WinUI 3 TextBox).
        if (TryFocusViaUiAutomation(cursor))
        {
            return;
        }

        // Fallback: classic Win32 child input controls (Edit, RichEdit, EXCEL<, EXCEL7, ComboBox, etc.).
        if (childHwnd is nint hwnd && hwnd != 0 && ControlFocusPolicy.IsFocusableWin32ChildClass(childClassName))
        {
            TryFocusWin32Child(hwnd);
        }
    }

    private static bool TryFocusViaUiAutomation(PointInt cursor)
    {
        try
        {
            var element = AutomationElement.FromPoint(new System.Windows.Point(cursor.X, cursor.Y));
            var current = element;

            for (var depth = 0; depth < 4 && current is not null; depth++)
            {
                var controlType = current.Current.ControlType?.ProgrammaticName;
                if (ControlFocusPolicy.IsFocusableControlType(controlType))
                {
                    if (!current.Current.IsEnabled || !current.Current.IsKeyboardFocusable)
                    {
                        return false;
                    }

                    if (current.Current.HasKeyboardFocus)
                    {
                        return true;
                    }

                    current.SetFocus();
                    return true;
                }

                current = TreeWalker.ControlViewWalker.GetParent(current);
            }
        }
        catch
        {
            // Ignore transient UIA failures (element vanished, cross-process timeout, etc.).
        }

        return false;
    }

    private static void TryFocusWin32Child(nint childHwnd)
    {
        var targetTid = Win32Native.GetWindowThreadProcessId(childHwnd, out _);
        if (targetTid == 0)
        {
            return;
        }

        var guiInfo = new Win32Native.GUITHREADINFO
        {
            cbSize = (uint)Marshal.SizeOf<Win32Native.GUITHREADINFO>(),
        };

        if (Win32Native.GetGUIThreadInfo(targetTid, ref guiInfo) && guiInfo.hwndFocus == childHwnd)
        {
            return;
        }

        var currentTid = Win32Native.GetCurrentThreadId();
        var attached = false;
        try
        {
            if (targetTid != currentTid)
            {
                attached = Win32Native.AttachThreadInput(currentTid, targetTid, true);
            }

            Win32Native.SetFocus(childHwnd);
        }
        finally
        {
            if (attached)
            {
                Win32Native.AttachThreadInput(currentTid, targetTid, false);
            }
        }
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
