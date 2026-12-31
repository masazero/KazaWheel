using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Installs a global WH_MOUSE_LL hook and delegates all side effects (window activation,
/// input control focus, tab switching, horizontal scroll injection, Core Audio volume/mute,
/// Always-on-Top toggling) to a background worker thread so the hook callback always completes
/// in sub-millisecond time.
/// </summary>
internal sealed class MouseHookService : IDisposable
{
    private const uint HitTestTimeoutMs = 50;

    private readonly WindowActivator _windowActivator;
    private readonly HorizontalScrollInjector _horizontalScrollInjector;
    private readonly TabSwitchInjector _tabSwitchInjector;
    private readonly CoreAudioVolumeController _volumeController;
    private readonly TaskbarVolumeLocator _volumeLocator;
    private readonly TabStripLocator _tabStripLocator;
    private readonly ProcessNameCache _processNameCache;
    private readonly TopMostToggler _topMostToggler;
    private readonly Func<KazaWheelSettings> _settingsProvider;
    private readonly Action<AudioStatus>? _onAudioChanged;
    private readonly Action<TopMostToggleResult>? _onTopMostToggled;

    // Keep delegate rooted for the lifetime of the hook to prevent GC collection.
    private readonly Win32Native.LowLevelMouseProc _hookProc;
    private readonly BlockingCollection<Action> _workQueue = new(boundedCapacity: 256);
    private readonly Thread _workerThread;

    private nint _hookHandle;
    private bool _suppressNextMButtonUp;
    private bool _suppressNextLButtonUp;
    private bool _disposed;

    public MouseHookService(
        WindowActivator windowActivator,
        HorizontalScrollInjector horizontalScrollInjector,
        TabSwitchInjector tabSwitchInjector,
        CoreAudioVolumeController volumeController,
        TaskbarVolumeLocator volumeLocator,
        TabStripLocator tabStripLocator,
        ProcessNameCache processNameCache,
        TopMostToggler topMostToggler,
        Func<KazaWheelSettings> settingsProvider,
        Action<AudioStatus>? onAudioChanged = null,
        Action<TopMostToggleResult>? onTopMostToggled = null)
    {
        _windowActivator = windowActivator;
        _horizontalScrollInjector = horizontalScrollInjector;
        _tabSwitchInjector = tabSwitchInjector;
        _volumeController = volumeController;
        _volumeLocator = volumeLocator;
        _tabStripLocator = tabStripLocator;
        _processNameCache = processNameCache;
        _topMostToggler = topMostToggler;
        _settingsProvider = settingsProvider;
        _onAudioChanged = onAudioChanged;
        _onTopMostToggled = onTopMostToggled;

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
        if (nCode >= 0)
        {
            if (wParam == Win32Native.WM_MOUSEWHEEL)
            {
                if (HandleMouseWheel(lParam))
                {
                    return 1;
                }
            }
            else if (wParam == Win32Native.WM_MBUTTONUP)
            {
                if (_suppressNextMButtonUp)
                {
                    _suppressNextMButtonUp = false;
                    return 1;
                }
            }
            else if (wParam == Win32Native.WM_MBUTTONDOWN)
            {
                if (HandleMiddleButtonDown(lParam))
                {
                    return 1;
                }
            }
            else if (wParam == Win32Native.WM_LBUTTONUP)
            {
                if (_suppressNextLButtonUp)
                {
                    _suppressNextLButtonUp = false;
                    return 1;
                }
            }
            else if (wParam == Win32Native.WM_LBUTTONDOWN)
            {
                if (HandleLeftButtonDown(lParam))
                {
                    return 1;
                }
            }
        }

        return Win32Native.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    private bool HandleMouseWheel(nint lParam)
    {
        var hookStruct = Marshal.PtrToStructure<Win32Native.MSLLHOOKSTRUCT>(lParam);
        if (hookStruct.dwExtraInfo == Win32Native.InjectedExtraInfo)
        {
            return false;
        }

        var settings = _settingsProvider();
        if (settings.IsPaused)
        {
            return false;
        }

        var cursor = new PointInt(hookStruct.pt.X, hookStruct.pt.Y);
        var wheelDelta = unchecked((short)((hookStruct.mouseData >> 16) & 0xFFFF));

        var (isOverTaskbar, candidate) = _windowActivator.InspectWindowUnderCursor(cursor);
        if (isOverTaskbar)
        {
            _volumeLocator.RequestRefreshIfStale(TimeSpan.FromSeconds(3));
        }

        string? processName = null;
        if (!isOverTaskbar && settings.ExcludedProcesses.Count > 0 && candidate is { Handle: not 0 })
        {
            processName = _processNameCache.GetProcessNameForWindow(candidate.Handle, candidate.RawChildHandle);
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
            IsOverTabStrip: isOverTabStrip,
            ProcessName: processName);

        var decision = WheelRouter.Route(input, settings, _volumeLocator.GetCachedVolumeHitRect());
        DispatchWheelDecision(decision, settings);

        return decision.SuppressOriginalWheel;
    }

    private bool HandleMiddleButtonDown(nint lParam)
    {
        var settings = _settingsProvider();
        if (settings.IsPaused || !settings.EnableTaskbarMiddleClickMute)
        {
            return false;
        }

        var hookStruct = Marshal.PtrToStructure<Win32Native.MSLLHOOKSTRUCT>(lParam);
        if (hookStruct.dwExtraInfo == Win32Native.InjectedExtraInfo)
        {
            return false;
        }

        var cursor = new PointInt(hookStruct.pt.X, hookStruct.pt.Y);
        var decision = MouseButtonRouter.RouteMiddleClick(
            cursor,
            Win32Native.IsKeyDown(Win32Native.VK_SHIFT),
            Win32Native.IsKeyDown(Win32Native.VK_CONTROL),
            Win32Native.IsKeyDown(Win32Native.VK_MENU),
            settings,
            _volumeLocator.GetCachedVolumeHitRect());

        if (!decision.SuppressClick || !decision.ToggleMasterMute)
        {
            return false;
        }

        _suppressNextMButtonUp = true;
        TryEnqueue(() =>
        {
            var status = _volumeController.ToggleMute();
            if (status is AudioStatus audioStatus)
            {
                _onAudioChanged?.Invoke(audioStatus);
            }
        });

        return true;
    }

    private bool HandleLeftButtonDown(nint lParam)
    {
        var settings = _settingsProvider();
        if (settings.IsPaused || !settings.EnableTitleBarShiftClickTopMost)
        {
            return false;
        }

        // Fast-path: ignore 99.9% of left clicks immediately when Shift-only is not held.
        var isShiftOnly = Win32Native.IsKeyDown(Win32Native.VK_SHIFT) &&
                          !Win32Native.IsKeyDown(Win32Native.VK_CONTROL) &&
                          !Win32Native.IsKeyDown(Win32Native.VK_MENU);
        if (!isShiftOnly)
        {
            return false;
        }

        var hookStruct = Marshal.PtrToStructure<Win32Native.MSLLHOOKSTRUCT>(lParam);
        if (hookStruct.dwExtraInfo == Win32Native.InjectedExtraInfo)
        {
            return false;
        }

        var cursor = new PointInt(hookStruct.pt.X, hookStruct.pt.Y);
        var (isOverTaskbar, candidate) = _windowActivator.InspectWindowUnderCursor(cursor);
        if (isOverTaskbar || candidate is not { Handle: not 0 })
        {
            return false;
        }

        var isExcluded = false;
        if (settings.ExcludedProcesses.Count > 0)
        {
            var processName = _processNameCache.GetProcessNameForWindow(candidate.Handle, candidate.RawChildHandle);
            isExcluded = ExclusionPolicy.IsExcluded(processName, settings.ExcludedProcesses);
        }

        if (isExcluded)
        {
            return false;
        }

        var isOnCaption = IsPointOnWindowCaption(candidate.Handle, candidate.RawChildHandle, cursor);
        var decision = MouseButtonRouter.RouteShiftLeftClickOnTitleBar(
            candidate,
            isShiftOnly: true,
            isOnCaption: isOnCaption,
            isExcludedApp: false,
            settings);

        if (!decision.SuppressClick || decision.ToggleTopMostWindowHandle is not nint handle)
        {
            return false;
        }

        _suppressNextLButtonUp = true;
        TryEnqueue(() =>
        {
            var result = _topMostToggler.Toggle(handle);
            if (result.Succeeded)
            {
                _onTopMostToggled?.Invoke(result);
            }
        });

        return true;
    }

    private static bool IsPointOnWindowCaption(nint rootHwnd, nint rawChildHwnd, PointInt cursor)
    {
        var coords = Win32Native.MakeLParam(cursor.X, cursor.Y);

        if (QueryHitTestCaption(rootHwnd, coords))
        {
            return true;
        }

        if (rawChildHwnd != 0 && rawChildHwnd != rootHwnd)
        {
            return QueryHitTestCaption(rawChildHwnd, coords);
        }

        return false;
    }

    private static bool QueryHitTestCaption(nint hwnd, nint lParamCoords)
    {
        var ok = Win32Native.SendMessageTimeout(
            hwnd,
            Win32Native.WM_NCHITTEST,
            0,
            lParamCoords,
            Win32Native.SMTO_ABORTIFHUNG,
            HitTestTimeoutMs,
            out var hitResult);

        return ok != 0 && hitResult == Win32Native.HTCAPTION;
    }

    private void DispatchWheelDecision(WheelDecision decision, KazaWheelSettings settings)
    {
        if (decision.VolumeNotches is float notches)
        {
            TryEnqueue(() =>
            {
                var status = _volumeController.AdjustMasterVolume(
                    notches,
                    settings.VolumeStepPercent,
                    settings.UnmuteOnVolumeUp);
                if (status is AudioStatus audioStatus)
                {
                    _onAudioChanged?.Invoke(audioStatus);
                }
            });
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
