using System.Collections.Concurrent;
using System.Text;
using KazaWheel.Core;

namespace KazaWheel.App.Native;

/// <summary>
/// Lock-free TTL cache mapping Win32 process IDs to normalized lowercase executable names
/// (e.g. "mstsc.exe") so exclusion checks inside WH_MOUSE_LL stay O(1) without blocking.
/// Also resolves the hosted UWP process behind ApplicationFrameWindow when possible.
/// </summary>
internal sealed class ProcessNameCache
{
    private const int MaxCacheEntries = 256;
    private const long CacheTtlMs = 60_000;

    private static readonly HashSet<string> PickerIgnoredProcesses = new(StringComparer.Ordinal)
    {
        "kazawheel.exe",
        "explorer.exe",
        "applicationframehost.exe",
        "shellexperiencehost.exe",
        "searchhost.exe",
        "startmenuexperiencehost.exe",
        "textinputhost.exe",
        "lockapp.exe",
    };

    private readonly record struct CacheEntry(string Name, long CachedAtTick);

    private readonly ConcurrentDictionary<uint, CacheEntry> _cache = new();

    public string GetProcessNameForWindow(nint rootHwnd, nint rawChildHwnd = 0)
    {
        if (rootHwnd == 0)
        {
            return string.Empty;
        }

        // For UWP Store apps hosted inside ApplicationFrameHost, prefer the child CoreWindow's process.
        if (rawChildHwnd != 0 && rawChildHwnd != rootHwnd)
        {
            var rootName = GetProcessNameByWindowHandle(rootHwnd);
            if (string.Equals(rootName, "applicationframehost.exe", StringComparison.Ordinal))
            {
                var childName = GetProcessNameByWindowHandle(rawChildHwnd);
                if (childName.Length > 0 && !string.Equals(childName, "applicationframehost.exe", StringComparison.Ordinal))
                {
                    return childName;
                }
            }

            return rootName;
        }

        return GetProcessNameByWindowHandle(rootHwnd);
    }

    public string GetProcessNameByWindowHandle(nint hwnd)
    {
        if (hwnd == 0)
        {
            return string.Empty;
        }

        _ = Win32Native.GetWindowThreadProcessId(hwnd, out var pid);
        return pid == 0 ? string.Empty : GetProcessNameByPid(pid);
    }

    public string GetProcessNameByPid(uint pid)
    {
        if (pid == 0)
        {
            return string.Empty;
        }

        var now = Environment.TickCount64;
        if (_cache.TryGetValue(pid, out var entry) && now - entry.CachedAtTick < CacheTtlMs)
        {
            return entry.Name;
        }

        var resolved = QueryProcessName(pid);
        if (_cache.Count >= MaxCacheEntries)
        {
            _cache.Clear();
        }

        _cache[pid] = new CacheEntry(resolved, now);
        return resolved;
    }

    /// <summary>
    /// Returns distinct normalized executable names of currently visible top-level application windows,
    /// suitable for populating the Settings GUI's "select from running apps" dropdown.
    /// </summary>
    public IReadOnlyList<string> GetRunningAppProcessNames()
    {
        var results = new HashSet<string>(StringComparer.Ordinal);

        Win32Native.EnumWindows((hwnd, _) =>
        {
            if (!Win32Native.IsWindowVisible(hwnd) || Win32Native.IsWindowCloaked(hwnd))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(Win32Native.GetWindowTitle(hwnd)))
            {
                return true;
            }

            var className = Win32Native.GetWindowClassName(hwnd);
            if (WindowActivationPolicy.IsExcludedRootClass(className))
            {
                return true;
            }

            var name = GetProcessNameByWindowHandle(hwnd);
            if (string.Equals(name, "applicationframehost.exe", StringComparison.Ordinal))
            {
                var coreChild = Win32Native.FindWindowEx(hwnd, 0, "Windows.UI.Core.CoreWindow", null);
                if (coreChild != 0)
                {
                    var childName = GetProcessNameByWindowHandle(coreChild);
                    if (childName.Length > 0)
                    {
                        name = childName;
                    }
                }
            }

            if (name.Length > 0 && !PickerIgnoredProcesses.Contains(name))
            {
                results.Add(name);
            }

            return true;
        }, 0);

        return results.OrderBy(static s => s, StringComparer.Ordinal).ToArray();
    }

    private static string QueryProcessName(uint pid)
    {
        var handle = Win32Native.OpenProcess(Win32Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (handle == 0)
        {
            return string.Empty;
        }

        try
        {
            var buffer = new StringBuilder(512);
            var size = (uint)buffer.Capacity;
            if (!Win32Native.QueryFullProcessImageName(handle, 0, buffer, ref size) || size == 0)
            {
                return string.Empty;
            }

            var fullPath = buffer.ToString(0, (int)size);
            return ExclusionPolicy.NormalizeProcessName(fullPath);
        }
        catch
        {
            return string.Empty;
        }
        finally
        {
            Win32Native.CloseHandle(handle);
        }
    }
}
