namespace KazaWheel.App.Native;

internal readonly record struct TopMostToggleResult(bool Succeeded, bool IsTopMost, string WindowTitle);

/// <summary>
/// Toggles the WS_EX_TOPMOST (Always-on-Top) state of a target window without stealing focus,
/// and verifies the actual resulting style for accurate OSD feedback.
/// </summary>
internal sealed class TopMostToggler
{
    public TopMostToggleResult Toggle(nint hwnd)
    {
        if (hwnd == 0 || !Win32Native.IsWindowVisible(hwnd))
        {
            return new TopMostToggleResult(false, false, string.Empty);
        }

        var exStyle = Win32Native.GetWindowLongPtr(hwnd, Win32Native.GWL_EXSTYLE);
        var currentlyTopMost = (exStyle & Win32Native.WS_EX_TOPMOST) != 0;
        var insertAfter = currentlyTopMost ? Win32Native.HWND_NOTOPMOST : Win32Native.HWND_TOPMOST;

        var ok = Win32Native.SetWindowPos(
            hwnd,
            insertAfter,
            0,
            0,
            0,
            0,
            Win32Native.SWP_NOMOVE | Win32Native.SWP_NOSIZE | Win32Native.SWP_NOACTIVATE);

        if (!ok)
        {
            return new TopMostToggleResult(false, currentlyTopMost, string.Empty);
        }

        var updatedExStyle = Win32Native.GetWindowLongPtr(hwnd, Win32Native.GWL_EXSTYLE);
        var isNowTopMost = (updatedExStyle & Win32Native.WS_EX_TOPMOST) != 0;
        var title = Win32Native.GetWindowTitle(hwnd);
        return new TopMostToggleResult(true, isNowTopMost, title);
    }
}
