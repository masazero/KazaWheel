namespace KazaWheel.Core;

/// <summary>
/// Decides whether a top-level window under the cursor should be brought to the foreground on wheel scroll.
/// Excludes Windows shell chrome and transient popups while allowing Win32, UWP (ApplicationFrameWindow),
/// and WinUI 3 (WinUIDesktopWin32WindowClass) app windows.
/// </summary>
public static class WindowActivationPolicy
{
    private static readonly HashSet<string> ExcludedRootClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        // Standalone shell flyouts (Start, Search, Quick Settings) have CoreWindow as their GA_ROOT.
        // UWP Store apps have ApplicationFrameWindow as their GA_ROOT, so they are NOT excluded here.
        "Windows.UI.Core.CoreWindow",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "XamlExplorerHostIslandWindow",
        "tooltips_class32",
        "#32768", // Standard popup context menu
        "TaskListThumbnailWnd",
        "TaskSwitcherWnd",
        "MultitaskingViewFrame",
        "ForegroundStaging",
    };

    public static bool IsExcludedRootClass(string? className) =>
        !string.IsNullOrWhiteSpace(className) && ExcludedRootClassNames.Contains(className);

    public static bool ShouldActivate(WindowCandidate? candidate)
    {
        if (candidate is null || candidate.Handle == 0)
        {
            return false;
        }

        if (candidate.IsForeground ||
            !candidate.IsVisible ||
            candidate.IsCloaked ||
            candidate.IsDisabled ||
            candidate.HasNoActivateStyle)
        {
            return false;
        }

        return !IsExcludedRootClass(candidate.ClassName);
    }
}
