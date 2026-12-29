using System.Windows.Automation;
using KazaWheel.Core;
using Microsoft.Win32;

namespace KazaWheel.App.Native;

/// <summary>
/// Periodically discovers the Windows 11 taskbar volume / quick-settings icon rectangle on a background thread
/// using UI Automation, exposing a lock-free cached snapshot for O(1) hit-testing inside WH_MOUSE_LL.
/// </summary>
internal sealed class TaskbarVolumeLocator : IDisposable
{
    private sealed record CachedSnapshot(RectInt? HitRect, DateTime UpdatedAtUtc, string StatusText);

    private volatile CachedSnapshot _snapshot = new(null, DateTime.MinValue, "未検出");
    private int _refreshing;
    private readonly System.Threading.Timer _refreshTimer;
    private bool _disposed;

    public TaskbarVolumeLocator()
    {
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        _refreshTimer = new System.Threading.Timer(_ => RequestRefreshAsync(), null, TimeSpan.FromMilliseconds(300), TimeSpan.FromSeconds(10));
    }

    public RectInt? GetCachedVolumeHitRect() => _snapshot.HitRect;

    public string GetStatusSummary() => _snapshot.StatusText;

    public void RequestRefreshIfStale(TimeSpan maxAge)
    {
        if (DateTime.UtcNow - _snapshot.UpdatedAtUtc >= maxAge)
        {
            RequestRefreshAsync();
        }
    }

    public void RequestRefreshAsync()
    {
        if (_disposed || Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0)
        {
            return;
        }

        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                var found = ScanTaskbarForVolumeIcon();
                var status = found.HasValue
                    ? $"検出済み ({found.Value.Left},{found.Value.Top} {found.Value.Width}x{found.Value.Height})"
                    : "未検出（再検出をお試しください）";

                _snapshot = new CachedSnapshot(found, DateTime.UtcNow, status);
            }
            catch
            {
                // Keep last known good snapshot if Explorer is temporarily restarting.
            }
            finally
            {
                Interlocked.Exchange(ref _refreshing, 0);
            }
        });
    }

    private static RectInt? ScanTaskbarForVolumeIcon()
    {
        var primaryTray = Win32Native.FindWindow("Shell_TrayWnd", null);
        if (primaryTray == 0)
        {
            return null;
        }

        return ScanSingleTaskbarWindow(primaryTray);
    }

    private static RectInt? ScanSingleTaskbarWindow(nint taskbarHwnd)
    {
        var root = AutomationElement.FromHandle(taskbarHwnd);
        if (root is null)
        {
            return null;
        }

        var buttonCondition = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
        var buttons = root.FindAll(TreeScope.Descendants, buttonCondition);
        if (buttons is null || buttons.Count == 0)
        {
            return null;
        }

        RectInt? matchedButton = null;
        var allButtonRects = new List<RectInt>(buttons.Count);

        for (var i = 0; i < buttons.Count; i++)
        {
            try
            {
                var el = buttons[i];
                var bounds = el.Current.BoundingRectangle;
                if (bounds.IsEmpty || double.IsInfinity(bounds.Width) || double.IsInfinity(bounds.Height) ||
                    bounds.Width <= 0 || bounds.Height <= 0)
                {
                    continue;
                }

                var rect = new RectInt(
                    Left: (int)Math.Floor(bounds.Left),
                    Top: (int)Math.Floor(bounds.Top),
                    Right: (int)Math.Ceiling(bounds.Right),
                    Bottom: (int)Math.Ceiling(bounds.Bottom));

                allButtonRects.Add(rect);

                if (matchedButton is null &&
                    VolumeHitTestPolicy.IsVolumeElementMatch(
                        el.Current.ClassName,
                        el.Current.AutomationId,
                        el.Current.Name))
                {
                    matchedButton = rect;
                }
            }
            catch (ElementNotAvailableException)
            {
                // Transient UIA element disappeared while scanning; skip it.
            }
        }

        if (!matchedButton.HasValue)
        {
            return null;
        }

        return VolumeHitTestPolicy.ComputeExpandedHitRect(matchedButton.Value, allButtonRects);
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        RequestRefreshAsync();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _refreshTimer.Dispose();
    }
}
