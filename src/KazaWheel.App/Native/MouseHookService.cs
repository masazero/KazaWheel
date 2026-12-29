using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Installs a global WH_MOUSE_LL hook and delegates all side effects (window activation,
/// input control focus, tab switching, horizontal scroll injection, Core Audio volume changes)
/// to a background worker thread so the hook callback always completes in sub-millisecond time.
/// </summary>
internal sealed class MouseHookService : IDisposable
{
    private readonly WindowActivator _windowActivator;
    private readonly HorizontalScrollInjector _horizontalScrollInjector;
    private readonly TabSwitchInjector _tabSwitchInjector;
    private readonly CoreAudioVolumeController _volumeController;
    private readonly TaskbarVolumeLocator _volumeLocator;
    private readonly TabStripLocator _tabStripLocator;
    private readonly Func<KazaWheelSettings> _settingsProvider;

    // Keep delegate rooted for the lifetime of the hook to prevent GC collection.
    private readonly Win32Native.LowLevelMouseProc _hookProc;
    private readonly BlockingCollection<Action> _workQueue = new(boundedCapacity: 256);
    private readonly Thread _workerThread;

    private nint _hookHandle;
    private bool _disposed;

    public MouseHookService(
        WindowActivator windowActivator,
        HorizontalScrollInjector horizontalScrollInjector,
        TabSwitchInjector tabSwitchInjector,
        CoreAudioVolumeController volumeController,
        TaskbarVolumeLocator volumeLocator,
        TabStripLocator tabStripLocator,
        Func<KazaWheelSettings> settingsProvider)
    {
        _windowActivator = windowActivator;
        _horizontalScrollInjector = horizontalScrollInjector;
        _tabSwitchInjector = tabSwitchInjector;
        _volumeController = volumeController;
        _volumeLocator = volumeLocator;
        _tabStripLocator = tabStripLocator;
        _settingsProvider = settingsProvider;

        _hookProc = HookCallback;
        _workerThread = new Thread(WorkerLoop)
        {
            Name = "KazaWheel.Worker",
            IsBackground = true,
        };
        _workerThread.SetApartmentState(ApartmentState.MTA);
    }

    public void Start()
    {
        if (_hookHandle != 0)
        {
            return;
        }

        _workerThread.Start();

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        var moduleHandle = Win32Native.GetModuleHandle(module?.ModuleName);

        _hookHandle = Win32Native.SetWindowsHookEx(Win32Native.WH_MOUSE_LL, _hookProc, moduleHandle, 0);
        if (_hookHandle == 0)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "WH_MOUSE_LL フックの登録に失敗しました。");
        }
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && wParam == Win32Native.WM_MOUSEWHEEL)
        {
            var hookStruct = Marshal.PtrToStructure<Win32Native.MSLLHOOKSTRUCT>(lParam);
            var isInjected = hookStruct.dwExtraInfo == Win32Native.InjectedExtraInfo;

            if (!isInjected)
            {
                var settings = _settingsProvider();
                if (!settings.IsPaused)
                {
                    var cursor = new PointInt(hookStruct.pt.X, hookStruct.pt.Y);
                    var wheelDelta = unchecked((short)((hookStruct.mouseData >> 16) & 0xFFFF));

                    var (isOverTaskbar, candidate) = _windowActivator.InspectWindowUnderCursor(cursor);
                    if (isOverTaskbar)
                    {
                        _volumeLocator.RequestRefreshIfStale(TimeSpan.FromSeconds(3));
                    }

                    var isOverTabStrip = false;
                    if (settings.EnableTabSwitchOnWheel && !isOverTaskbar && candidate is { Handle: not 0 })
                    {
                        isOverTabStrip = _tabStripLocator.IsPointOverTabStrip(
                            candidate.Handle,
                            candidate.ClassName,
                            candidate.RawChildClassName,
                            cursor);
                    }

                    var input = new WheelInput(
                        Cursor: cursor,
                        WheelDelta: wheelDelta,
                        IsShiftDown: Win32Native.IsKeyDown(Win32Native.VK_SHIFT),
                        IsCtrlDown: Win32Native.IsKeyDown(Win32Native.VK_CONTROL),
                        IsAltDown: Win32Native.IsKeyDown(Win32Native.VK_MENU),
                        IsInjected: false,
                        IsOverTaskbar: isOverTaskbar,
                        WindowUnderCursor: candidate,
                        IsOverTabStrip: isOverTabStrip);

                    var decision = WheelRouter.Route(input, settings, _volumeLocator.GetCachedVolumeHitRect());
                    DispatchDecision(decision, settings);

                    if (decision.SuppressOriginalWheel)
                    {
                        return 1;
                    }
                }
            }
        }

        return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private void DispatchDecision(WheelDecision decision, KazaWheelSettings settings)
    {
        if (decision.VolumeNotches is float notches)
        {
            TryEnqueue(() => _volumeController.AdjustMasterVolume(
                notches,
                settings.VolumeStepPercent,
                settings.UnmuteOnVolumeUp));
            return;
        }

        if (decision.TabSwitch is TabSwitchCommand tabCommand)
        {
            var activateHandle = decision.ActivateWindowHandle;
            TryEnqueue(() =>
            {
                if (activateHandle is nint hwnd)
                {
                    _windowActivator.ActivateWindow(hwnd);
                    // Brief pause so newly activated window receives the tab-switch shortcut cleanly.
                    Thread.Sleep(25);
                }

                _tabSwitchInjector.SwitchTab(tabCommand);
            });
            return;
        }

        if (decision.ActivateWindowHandle is nint handle)
        {
            TryEnqueue(() => _windowActivator.ActivateWindow(handle));
        }

        if (decision.FocusControlAtPoint is PointInt focusPoint)
        {
            var childHandle = decision.FocusChildWindowHandle;
            var childClass = decision.FocusChildClassName;
            TryEnqueue(() => _windowActivator.FocusControlUnderCursor(focusPoint, childHandle, childClass));
        }

        if (decision.InjectHorizontalDelta is int hDelta)
        {
            var strategy = decision.HorizontalStrategy;
            TryEnqueue(() => _horizontalScrollInjector.InjectHorizontalScroll(hDelta, strategy));
        }
    }

    private void TryEnqueue(Action action)
    {
        if (_disposed || _workQueue.IsAddingCompleted)
        {
            return;
        }

        _workQueue.TryAdd(action);
    }

    private void WorkerLoop()
    {
        foreach (var action in _workQueue.GetConsumingEnumerable())
        {
            try
            {
                action();
            }
            catch
            {
                // Never crash the background worker on transient Win32/COM errors.
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_hookHandle != 0)
        {
            Win32Native.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }

        _workQueue.CompleteAdding();
        _workerThread.Join(TimeSpan.FromSeconds(1));
        _workQueue.Dispose();
    }
}
