namespace KazaWheel.Core;

/// <summary>
/// Selects the horizontal scroll injection method based on the target application.
/// Excel (XLMAIN / EXCEL7) ignores generic MOUSEEVENTF_HWHEEL and natively scrolls horizontally
/// on Ctrl + Shift + vertical WM_MOUSEWHEEL.
/// </summary>
public static class HorizontalScrollPolicy
{
    public static HorizontalScrollStrategy ResolveStrategy(string? rootClassName, string? childClassName)
    {
        if (string.Equals(rootClassName, "XLMAIN", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(childClassName, "EXCEL7", StringComparison.OrdinalIgnoreCase))
        {
            return HorizontalScrollStrategy.ExcelCtrlShiftWheel;
        }

        return HorizontalScrollStrategy.StandardHWheel;
    }

    public static int ComputeDelta(int originalWheelDelta, HorizontalScrollStrategy strategy, bool invert)
    {
        return strategy switch
        {
            // In Excel, Ctrl+Shift+WheelDown (negative delta) natively scrolls right.
            HorizontalScrollStrategy.ExcelCtrlShiftWheel => invert ? -originalWheelDelta : originalWheelDelta,
            // In Win32 MOUSEEVENTF_HWHEEL, positive delta scrolls right, so wheel down (-120) maps to +120.
            _ => invert ? originalWheelDelta : -originalWheelDelta,
        };
    }
}
