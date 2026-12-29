using System.Runtime.InteropServices;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Injects horizontal scroll events reliably across both standard Windows apps and Microsoft Excel:
/// - Excel (XLMAIN / EXCEL7): uses Excel's native Ctrl + Shift + vertical wheel horizontal scroll.
/// - Other apps: temporarily releases Shift atomically around MOUSEEVENTF_HWHEEL so apps do not
///   ignore WM_MOUSEHWHEEL due to MK_SHIFT being set.
/// </summary>
internal sealed class HorizontalScrollInjector
{
    public void InjectHorizontalScroll(int delta, HorizontalScrollStrategy strategy)
    {
        if (delta == 0)
        {
            return;
        }

        if (strategy == HorizontalScrollStrategy.ExcelCtrlShiftWheel)
        {
            InjectExcelCtrlShiftWheel(delta);
            return;
        }

        InjectStandardHWheelWithoutShift(delta);
    }

    private static void InjectExcelCtrlShiftWheel(int verticalDelta)
    {
        var size = Marshal.SizeOf<Win32Native.INPUT>();
        var downAndWheel = new[]
        {
            Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: false),
            Win32Native.CreateWheelInput(Win32Native.MOUSEEVENTF_WHEEL, verticalDelta),
        };

        try
        {
            Win32Native.SendInput((uint)downAndWheel.Length, downAndWheel, size);
            // Brief yield so Excel's message loop observes Ctrl down even if it checks GetAsyncKeyState.
            Thread.Sleep(10);
        }
        finally
        {
            var ctrlUp = new[] { Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: true) };
            Win32Native.SendInput(1, ctrlUp, size);
        }
    }

    private static void InjectStandardHWheelWithoutShift(int horizontalDelta)
    {
        var lShiftDown = Win32Native.IsKeyDown(Win32Native.VK_LSHIFT);
        var rShiftDown = Win32Native.IsKeyDown(Win32Native.VK_RSHIFT);

        var batch = new List<Win32Native.INPUT>(5);

        if (lShiftDown)
        {
            batch.Add(Win32Native.CreateKeyInput(Win32Native.VK_LSHIFT, keyUp: true));
        }

        if (rShiftDown)
        {
            batch.Add(Win32Native.CreateKeyInput(Win32Native.VK_RSHIFT, keyUp: true));
        }

        batch.Add(Win32Native.CreateWheelInput(Win32Native.MOUSEEVENTF_HWHEEL, horizontalDelta));

        if (lShiftDown)
        {
            batch.Add(Win32Native.CreateKeyInput(Win32Native.VK_LSHIFT, keyUp: false));
        }

        if (rShiftDown)
        {
            batch.Add(Win32Native.CreateKeyInput(Win32Native.VK_RSHIFT, keyUp: false));
        }

        var array = batch.ToArray();
        Win32Native.SendInput((uint)array.Length, array, Marshal.SizeOf<Win32Native.INPUT>());
    }
}
