using System.Runtime.InteropServices;

namespace KazaWheel.App.Native;

/// <summary>
/// Injects native Windows horizontal mouse wheel events (MOUSEEVENTF_HWHEEL)
/// tagged with InjectedExtraInfo so our low-level hook never loops.
/// </summary>
internal sealed class HorizontalScrollInjector
{
    public void InjectHorizontalWheel(int delta)
    {
        if (delta == 0)
        {
            return;
        }

        var inputs = new[]
        {
            new Win32Native.INPUT
            {
                type = Win32Native.INPUT_MOUSE,
                u = new Win32Native.INPUTUNION
                {
                    mi = new Win32Native.MOUSEINPUT
                    {
                        dx = 0,
                        dy = 0,
                        mouseData = unchecked((uint)delta),
                        dwFlags = Win32Native.MOUSEEVENTF_HWHEEL,
                        time = 0,
                        dwExtraInfo = Win32Native.InjectedExtraInfo,
                    },
                },
            },
        };

        Win32Native.SendInput(1, inputs, Marshal.SizeOf<Win32Native.INPUT>());
    }
}
