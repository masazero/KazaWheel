namespace KazaWheel.Core;

public sealed record UpdateCheckResult(
    bool IsUpdateAvailable,
    string CurrentVersion,
    string LatestVersion,
    string ReleaseUrl);

/// <summary>
/// Formats assembly/informational versions into a consistent "vX.Y.Z" display string
/// and compares semantic versions against GitHub Release tags.
/// </summary>
public static class AppVersionPolicy
{
    public const string DefaultReleasesUrl = "https://github.com/masazero/KazaWheel/releases/latest";

    public static string FormatDisplayVersion(string? informationalVersion, Version? assemblyVersion)
    {
        if (!string.IsNullOrWhiteSpace(informationalVersion))
        {
            var trimmed = informationalVersion.Trim();
            var plusIdx = trimmed.IndexOf('+');
            if (plusIdx >= 0)
            {
                trimmed = trimmed[..plusIdx];
            }

            trimmed = trimmed.TrimStart('v', 'V');
            if (!string.IsNullOrWhiteSpace(trimmed))
            {
                return $"v{trimmed}";
            }
        }

        if (assemblyVersion is not null)
        {
            var build = Math.Max(0, assemblyVersion.Build);
            return $"v{assemblyVersion.Major}.{assemblyVersion.Minor}.{build}";
        }

        return "v0.0.0-dev";
    }

    public static UpdateCheckResult CompareVersions(string currentVersion, string latestTagName, string? releaseUrl)
    {
        var currentDisplay = FormatDisplayVersion(currentVersion, null);
        var latestDisplay = FormatDisplayVersion(latestTagName, null);
        var url = string.IsNullOrWhiteSpace(releaseUrl) ? DefaultReleasesUrl : releaseUrl.Trim();

        var isUpdateAvailable = IsNewer(currentDisplay, latestDisplay);
        return new UpdateCheckResult(isUpdateAvailable, currentDisplay, latestDisplay, url);
    }

    private static bool IsNewer(string currentDisplay, string latestDisplay)
    {
        var (curVer, curPre) = ParseSemVer(currentDisplay);
        var (latVer, latPre) = ParseSemVer(latestDisplay);

        var cmp = latVer.CompareTo(curVer);
        if (cmp != 0)
        {
            return cmp > 0;
        }

        // Release version (no prerelease suffix) is newer than a prerelease of the same numeric version.
        if (curPre && !latPre)
        {
            return true;
        }

        return false;
    }

    private static (Version Numeric, bool IsPrerelease) ParseSemVer(string versionText)
    {
        var text = versionText.Trim().TrimStart('v', 'V');
        var plusIdx = text.IndexOf('+');
        if (plusIdx >= 0)
        {
            text = text[..plusIdx];
        }

        var dashIdx = text.IndexOf('-');
        var isPrerelease = dashIdx >= 0;
        var numericPart = isPrerelease ? text[..dashIdx] : text;

        var parts = numericPart.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var major = parts.Length > 0 && int.TryParse(parts[0], out var m) ? m : 0;
        var minor = parts.Length > 1 && int.TryParse(parts[1], out var n) ? n : 0;
        var patch = parts.Length > 2 && int.TryParse(parts[2], out var p) ? p : 0;

        return (new Version(major, minor, patch), isPrerelease);
    }
}
