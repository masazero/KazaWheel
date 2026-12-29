namespace KazaWheel.Core;

/// <summary>
/// Pure policy for detecting tab header strips (excluding Office Ribbons and full-page tab bodies)
/// and choosing the right keyboard shortcut per Windows 11 application class.
/// </summary>
public static class TabStripPolicy
{
    private const int MaxThinTabBarHeightPx = 96;

    private static readonly HashSet<string> CtrlTabRootClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "CabinetWClass",                  // Windows 11 File Explorer
        "Notepad",                        // Windows 11 Notepad
        "CASCADIA_HOSTING_WINDOW_CLASS",  // Windows Terminal
        "ApplicationFrameWindow",         // UWP Store apps
    };

    public static TabSwitchShortcut ResolveShortcut(string? rootClassName, string? childClassName)
    {
        if (string.Equals(childClassName, "SysTabControl32", StringComparison.OrdinalIgnoreCase))
        {
            return TabSwitchShortcut.CtrlTab;
        }

        if (!string.IsNullOrWhiteSpace(rootClassName) && CtrlTabRootClasses.Contains(rootClassName))
        {
            return TabSwitchShortcut.CtrlTab;
        }

        // Browsers (Chrome/Edge/Brave/Vivaldi/Firefox), VS Code/Electron, Excel sheet tabs:
        // Ctrl+PageDown / Ctrl+PageUp always switch tabs in visual left-to-right order.
        return TabSwitchShortcut.CtrlPageUpDown;
    }

    public static TabSwitchDirection ResolveDirection(int wheelDelta, bool invert)
    {
        var wheelDown = wheelDelta < 0;
        var next = invert ? !wheelDown : wheelDown;
        return next ? TabSwitchDirection.Next : TabSwitchDirection.Previous;
    }

    public static bool IsExcludedTabElement(string? className, string? automationId, string? name)
    {
        if (!string.IsNullOrWhiteSpace(className) &&
            className.Contains("Ribbon", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(automationId) &&
            automationId.Contains("Ribbon", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(name) &&
            (name.Contains("リボン", StringComparison.OrdinalIgnoreCase) ||
             name.Contains("Ribbon", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// For thin horizontal tab bars (browsers, Win11 Explorer/Notepad/Terminal, VS Code), keeps the
    /// full container rect so scrolling on empty space next to the "+" button still switches tabs.
    /// For tall tab containers that wrap the content body (Win32 SysTabControl32 / WPF TabControl),
    /// returns the union rect of the TabItem headers only.
    /// </summary>
    public static RectInt ComputeTabStripRect(RectInt tabContainerRect, IReadOnlyList<RectInt> tabItemRects)
    {
        if (!tabContainerRect.IsEmpty &&
            tabContainerRect.Height <= MaxThinTabBarHeightPx &&
            tabContainerRect.Width > tabContainerRect.Height)
        {
            return tabContainerRect;
        }

        var hasValid = false;
        var left = int.MaxValue;
        var top = int.MaxValue;
        var right = int.MinValue;
        var bottom = int.MinValue;

        foreach (var item in tabItemRects)
        {
            if (item.IsEmpty)
            {
                continue;
            }

            hasValid = true;
            left = Math.Min(left, item.Left);
            top = Math.Min(top, item.Top);
            right = Math.Max(right, item.Right);
            bottom = Math.Max(bottom, item.Bottom);
        }

        return hasValid ? new RectInt(left, top, right, bottom) : default;
    }

    public static bool IsPointOverAnyTabStrip(PointInt cursor, IReadOnlyList<RectInt>? tabStripRects)
    {
        if (tabStripRects is null || tabStripRects.Count == 0)
        {
            return false;
        }

        for (var i = 0; i < tabStripRects.Count; i++)
        {
            if (tabStripRects[i].Contains(cursor))
            {
                return true;
            }
        }

        return false;
    }
}
