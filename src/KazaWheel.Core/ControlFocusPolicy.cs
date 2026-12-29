namespace KazaWheel.Core;

/// <summary>
/// Determines which UI controls / Win32 child windows should receive keyboard focus
/// when scrolling over them (similar to KazaguruMouse's wheel-to-focus input feature),
/// while avoiding stealing focus onto toolbar/ribbon buttons or menus.
/// </summary>
public static class ControlFocusPolicy
{
    private static readonly HashSet<string> FocusableUiaControlTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ControlType.Edit",
        "ControlType.Document",
        "ControlType.ComboBox",
        "ControlType.DataGrid",
        "ControlType.Table",
        "ControlType.List",
        "ControlType.Tree",
    };

    private static readonly HashSet<string> ExactWin32ChildClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Edit",
        "EXCEL<",
        "EXCEL7",
        "ComboBox",
        "SysListView32",
        "SysTreeView32",
        "Scintilla",
        "ListBox",
    };

    public static bool IsFocusableControlType(string? controlTypeProgrammaticName) =>
        !string.IsNullOrWhiteSpace(controlTypeProgrammaticName) &&
        FocusableUiaControlTypes.Contains(controlTypeProgrammaticName);

    public static bool IsFocusableWin32ChildClass(string? className)
    {
        if (string.IsNullOrWhiteSpace(className))
        {
            return false;
        }

        if (ExactWin32ChildClasses.Contains(className))
        {
            return true;
        }

        return className.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase);
    }

    public static bool ShouldSkipThrottledFocus(
        PointInt current,
        PointInt lastPoint,
        long elapsedMs,
        int radiusPx = 12,
        long cooldownMs = 200)
    {
        if (elapsedMs >= cooldownMs)
        {
            return false;
        }

        var dx = Math.Abs(current.X - lastPoint.X);
        var dy = Math.Abs(current.Y - lastPoint.Y);
        return dx <= radiusPx && dy <= radiusPx;
    }
}
