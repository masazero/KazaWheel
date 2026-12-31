using System.Net.Http;
using System.Text.Json;
using KazaWheel.Core;

namespace KazaWheel.App;

/// <summary>
/// Checks the public GitHub Releases API for the latest KazaWheel release.
/// </summary>
internal sealed class UpdateChecker
{
    private const string LatestReleaseApiUrl = "https://api.github.com/repos/masazero/KazaWheel/releases/latest";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(8),
    };

    public async Task<UpdateCheckResult> CheckLatestAsync(string currentDisplayVersion, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, LatestReleaseApiUrl);
        request.Headers.UserAgent.ParseAdd($"KazaWheel/{currentDisplayVersion.TrimStart('v', 'V')}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using var response = await Http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);

        var root = doc.RootElement;
        var tagName = root.TryGetProperty("tag_name", out var tagProp) ? tagProp.GetString() : null;
        var htmlUrl = root.TryGetProperty("html_url", out var urlProp) ? urlProp.GetString() : null;

        if (string.IsNullOrWhiteSpace(tagName))
        {
            throw new InvalidOperationException("最新リリース情報の取得に失敗しました。");
        }

        return AppVersionPolicy.CompareVersions(currentDisplayVersion, tagName, htmlUrl);
    }
}
