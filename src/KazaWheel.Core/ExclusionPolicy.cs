namespace KazaWheel.Core;

/// <summary>
/// Normalizes executable/process names and checks whether a window's process is in the user's exclusion list.
/// </summary>
public static class ExclusionPolicy
{
    public static string NormalizeProcessName(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var trimmed = input.Trim().Trim('"');
        var sepIndex = trimmed.LastIndexOfAny(['\\', '/']);
        if (sepIndex >= 0 && sepIndex < trimmed.Length - 1)
        {
            trimmed = trimmed[(sepIndex + 1)..];
        }

        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return string.Empty;
        }

        var lower = trimmed.ToLowerInvariant();
        return lower.EndsWith(".exe", StringComparison.Ordinal) ? lower : $"{lower}.exe";
    }

    public static bool IsExcluded(string? processName, IReadOnlyList<string>? excludedProcesses)
    {
        if (excludedProcesses is null || excludedProcesses.Count == 0)
        {
            return false;
        }

        var normalizedTarget = NormalizeProcessName(processName);
        if (normalizedTarget.Length == 0)
        {
            return false;
        }

        for (var i = 0; i < excludedProcesses.Count; i++)
        {
            if (string.Equals(normalizedTarget, NormalizeProcessName(excludedProcesses[i]), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static string[] NormalizeList(IEnumerable<string>? items)
    {
        if (items is null)
        {
            return [];
        }

        return items
            .Select(NormalizeProcessName)
            .Where(static s => s.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(static s => s, StringComparer.Ordinal)
            .ToArray();
    }
}
