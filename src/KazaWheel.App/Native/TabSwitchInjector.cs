using System.Runtime.InteropServices;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Sends keyboard shortcuts to switch tabs cleanly:
/// - Ctrl + PageDown / PageUp for browsers (Chrome/Edge/Firefox), VS Code/Electron, and Excel sheet tabs.
/// - Ctrl + Tab / Ctrl + Shift + Tab for Windows 11 File Explorer, Notepad, Windows Terminal, and classic TabControls.
/// </summary>
internal sealed class TabSwitchInjector
{
    public void SwitchTab(TabSwitchCommand command)
    {
        var inputs = command.Shortcut switch
        {
            TabSwitchShortcut.CtrlTab => BuildCtrlTabChord(command.Direction),
            _ => BuildCtrlPageUpDownChord(command.Direction),
        };

        Win32Native.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Win32Native.INPUT>());
    }

    private static Win32Native.INPUT[] BuildCtrlPageUpDownChord(TabSwitchDirection direction)
    {
        var pageKey = direction == TabSwitchDirection.Next ? Win32Native.VK_NEXT : Win32Native.VK_PRIOR;
        return
        [
            Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: false),
            Win32Native.CreateKeyInput(pageKey, keyUp: false, extendedKey: true),
            Win32Native.CreateKeyInput(pageKey, keyUp: true, extendedKey: true),
            Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: true),
        ];
    }

    private static Win32Native.INPUT[] BuildCtrlTabChord(TabSwitchDirection direction)
    {
        if (direction == TabSwitchDirection.Next)
        {
            return
            [
                Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: false),
                Win32Native.CreateKeyInput(Win32Native.VK_TAB, keyUp: false),
                Win32Native.CreateKeyInput(Win32Native.VK_TAB, keyUp: true),
                Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: true),
            ];
        }

        return
        [
            Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: false),
            Win32Native.CreateKeyInput(Win32Native.VK_LSHIFT, keyUp: false),
            Win32Native.CreateKeyInput(Win32Native.VK_TAB, keyUp: false),
            Win32Native.CreateKeyInput(Win32Native.VK_TAB, keyUp: true),
            Win32Native.CreateKeyInput(Win32Native.VK_LSHIFT, keyUp: true),
            Win32Native.CreateKeyInput(Win32Native.VK_LCONTROL, keyUp: true),
        ];
    }
}
