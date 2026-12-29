using System.Collections.Concurrent;
using System.Windows.Automation;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Caches tab-strip rectangles per top-level window on a background thread using UI Automation
/// so WH_MOUSE_LL hit-testing stays O(1) with zero hook latency.
/// </summary>
internal sealed class TabStripLocator : IDisposable
{
    private const int MaxCacheEntries = 12;

    private sealed record CachedTabEntry(RectInt WindowRect, RectInt[] TabRects, DateTime UpdatedAtUtc);

    private readonly ConcurrentDictionary<nint, CachedTabEntry> _cache = new();
    private readonly ConcurrentDictionary<nint, byte> _inFlight = new();
    private readonly Win32Native.WinEventDelegate _winEventProc;

    private nint _foregroundHook;
    private nint _moveSizeHook;
    private bool _disposed;

    public TabStripLocator()
    {
        _winEventProc = OnWinEvent;
    }

    public void Start()
    {
        const uint flags = Win32Native.WINEVENT_OUTOFCONTEXT | Win32Native.WINEVENT_SKIPOWNPROCESS;
        _foregroundHook = Win32Native.SetWinEventHook(
            Win32Native.EVENT_SYSTEM_FOREGROUND,
            Win32Native.EVENT_SYSTEM_FOREGROUND,
            0,
            _winEventProc,
            0,
            0,
            flags);

        _moveSizeHook = Win32Native.SetWinEventHook(
            Win32Native.EVENT_SYSTEM_MOVESIZEEND,
            Win32Native.EVENT_SYSTEM_MOVESIZEEND,
            0,
            _winEventProc,
            0,
            0,
            flags);

        var currentFg = Win32Native.GetForegroundWindow();
        if (currentFg != 0)
        {
            RequestRefreshAsync(currentFg);
        }
    }

    public bool IsPointOverTabStrip(
        nint rootHwnd,
        string rootClassName,
        string rawChildClassName,
        PointInt cursor)
    {
        if (rootHwnd == 0)
        {
            return false;
        }

        // Fast path for classic Win32 SysTabControl32 (Property Sheets, dialogs).
        if (string.Equals(rawChildClassName, "SysTabControl32", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!TryGetWindowRect(rootHwnd, out var currentWindowRect))
        {
            return false;
        }

        if (_cache.TryGetValue(rootHwnd, out var entry) && entry.WindowRect == currentWindowRect)
        {
            var isNearTopOrBottom =
                (cursor.Y - currentWindowRect.Top) <= 100 ||
                (currentWindowRect.Bottom - cursor.Y) <= 60;

            if (isNearTopOrBottom && DateTime.UtcNow - entry.UpdatedAtUtc > TimeSpan.FromSeconds(4))
            {
                RequestRefreshAsync(rootHwnd);
            }

            return TabStripPolicy.IsPointOverAnyTabStrip(cursor, entry.TabRects);
        }

        RequestRefreshAsync(rootHwnd);
        return false;
    }

    public void RequestRefreshAsync(nint hwnd)
    {
        if (_disposed || hwnd == 0)
        {
            return;
        }

        var rootHwnd = Win32Native.GetAncestor(hwnd, Win32Native.GA_ROOT);
        if (rootHwnd == 0)
        {
            rootHwnd = hwnd;
        }

        if (!_inFlight.TryAdd(rootHwnd, 0))
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(state =>
        {
            try
            {
                if (!TryGetWindowRect(rootHwnd, out var windowRect) || windowRect.IsEmpty)
                {
                    return;
                }

                var rootClass = Win32Native.GetWindowClassName(rootHwnd);
                var tabRects = ScanWindowForTabStrips(rootHwnd, rootClass, windowRect);
                _cache[rootHwnd] = new CachedTabEntry(windowRect, tabRects, DateTime.UtcNow);
                PruneCacheIfNeeded();
            }
            catch
            {
                // Ignore transient UIA/window errors when windows close mid-scan.
            }
            finally
            {
                _inFlight.TryRemove(rootHwnd, out _);
            }
        });
    }

    private void OnWinEvent(
        nint hWinEventHook,
        uint eventType,
        nint hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (hwnd != 0)
        {
            RequestRefreshAsync(hwnd);
        }
    }

    private static RectInt[] ScanWindowForTabStrips(nint rootHwnd, string rootClass, RectInt windowRect)
    {
        var root = AutomationElement.FromHandle(rootHwnd);
        if (root is null)
        {
            return [];
        }

        var isExcel = string.Equals(rootClass, "XLMAIN", StringComparison.OrdinalIgnoreCase);
        var excelMidY = windowRect.Top + (windowRect.Height / 2);
        var results = new List<RectInt>();

        var tabCondition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab);
        var tabItemCondition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem);

        var tabContainers = root.FindAll(TreeScope.Descendants, tabCondition);
        if (tabContainers is not null && tabContainers.Count > 0)
        {
            for (var i = 0; i < tabContainers.Count; i++)
            {
                try
                {
                    var tab = tabContainers[i];
                    if (TabStripPolicy.IsExcludedTabElement(
                        tab.Current.ClassName,
                        tab.Current.AutomationId,
                        tab.Current.Name))
                    {
                        continue;
                    }

                    var containerRect = ToRectInt(tab.Current.BoundingRectangle);
                    if (containerRect.IsEmpty)
                    {
                        continue;
                    }

                    // For Excel, never treat top Ribbon tabs as worksheet tabs.
                    if (isExcel && containerRect.Top < excelMidY)
                    {
                        continue;
                    }

                    var itemRects = CollectTabItemRects(tab, tabItemCondition);
                    var stripRect = TabStripPolicy.ComputeTabStripRect(containerRect, itemRects);
                    if (!stripRect.IsEmpty)
                    {
                        results.Add(stripRect);
                    }
                }
                catch (ElementNotAvailableException)
                {
                    // Skip vanished elements.
                }
            }
        }

        // Fallback: some WinUI/Electron/Chrome views expose TabItem elements without a Tab parent.
        if (results.Count == 0)
        {
            var items = root.FindAll(TreeScope.Descendants, tabItemCondition);
            if (items is not null && items.Count > 0)
            {
                var itemRects = new List<RectInt>(items.Count);
                for (var i = 0; i < items.Count; i++)
                {
                    try
                    {
                        var item = items[i];
                        if (TabStripPolicy.IsExcludedTabElement(
                            item.Current.ClassName,
                            item.Current.AutomationId,
                            item.Current.Name))
                        {
                            continue;
                        }

                        var r = ToRectInt(item.Current.BoundingRectangle);
                        if (r.IsEmpty)
                        {
                            continue;
                        }

                        if (isExcel && r.Top < excelMidY)
                        {
                            continue;
                        }

                        itemRects.Add(r);
                    }
                    catch (ElementNotAvailableException)
                    {
                    }
                }

                // Group TabItems that sit on the same horizontal row.
                foreach (var band in GroupHorizontalBands(itemRects))
                {
                    var union = TabStripPolicy.ComputeTabStripRect(default, band);
                    if (!union.IsEmpty)
                    {
                        results.Add(union);
                    }
                }
            }
        }

        return results.ToArray();
    }

    private static List<RectInt> CollectTabItemRects(AutomationElement tabContainer, Condition tabItemCondition)
    {
        var list = new List<RectInt>();
        var items = tabContainer.FindAll(TreeScope.Descendants, tabItemCondition);
        if (items is null)
        {
            return list;
        }

        for (var i = 0; i < items.Count; i++)
        {
            try
            {
                var r = ToRectInt(items[i].Current.BoundingRectangle);
                if (!r.IsEmpty)
                {
                    list.Add(r);
                }
            }
            catch (ElementNotAvailableException)
            {
            }
        }

        return list;
    }

    private static List<List<RectInt>> GroupHorizontalBands(List<RectInt> rects)
    {
        var bands = new List<List<RectInt>>();
        foreach (var r in rects)
        {
            var placed = false;
            foreach (var band in bands)
            {
                if (Math.Abs(band[0].Top - r.Top) <= 16)
                {
                    band.Add(r);
                    placed = true;
                    break;
                }
            }

            if (!placed)
            {
                bands.Add([r]);
            }
        }

        return bands;
    }

    private static RectInt ToRectInt(System.Windows.Rect bounds)
    {
        if (bounds.IsEmpty ||
            double.IsInfinity(bounds.Width) ||
            double.IsInfinity(bounds.Height) ||
            bounds.Width <= 0 ||
            bounds.Height <= 0)
        {
            return default;
        }

        return new RectInt(
            Left: (int)Math.Floor(bounds.Left),
            Top: (int)Math.Floor(bounds.Top),
            Right: (int)Math.Ceiling(bounds.Right),
            Bottom: (int)Math.Ceiling(bounds.Bottom));
    }

    private static bool TryGetWindowRect(nint hwnd, out RectInt rect)
    {
        if (Win32Native.GetWindowRect(hwnd, out var native))
        {
            rect = new RectInt(native.Left, native.Top, native.Right, native.Bottom);
            return !rect.IsEmpty;
        }

        rect = default;
        return false;
    }

    private void PruneCacheIfNeeded()
    {
        if (_cache.Count <= MaxCacheEntries)
        {
            return;
        }

        foreach (var oldest in _cache.OrderBy(kv => kv.Value.UpdatedAtUtc).Take(_cache.Count - MaxCacheEntries))
        {
            _cache.TryRemove(oldest.Key, out _);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_foregroundHook != 0)
        {
            Win32Native.UnhookWinEvent(_foregroundHook);
            _foregroundHook = 0;
        }

        if (_moveSizeHook != 0)
        {
            Win32Native.UnhookWinEvent(_moveSizeHook);
            _moveSizeHook = 0;
        }
    }
}
