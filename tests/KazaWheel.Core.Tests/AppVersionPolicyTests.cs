using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class AppVersionPolicyTests
{
    [Theory]
    [InlineData("0.3.3", "v0.3.3")]
    [InlineData("v0.3.3", "v0.3.3")]
    [InlineData("0.3.3+abc1234", "v0.3.3")]
    [InlineData("1.2.0-beta.1+deadbeef", "v1.2.0-beta.1")]
    [InlineData("", "v0.4.0")]
    [InlineData(null, "v0.4.0")]
    public void FormatDisplayVersion_NormalizesPrefixAndStripsBuildMetadata(string? infoVersion, string expected)
    {
        var fallback = new Version(0, 4, 0, 0);
        Assert.Equal(expected, AppVersionPolicy.FormatDisplayVersion(infoVersion, fallback));
    }

    [Fact]
    public void FormatDisplayVersion_ReturnsDevPlaceholder_WhenBothInputsMissing()
    {
        Assert.Equal("v0.0.0-dev", AppVersionPolicy.FormatDisplayVersion(null, null));
    }

    [Theory]
    [InlineData("0.3.3", "v0.3.4", true)]
    [InlineData("v0.3.3", "v0.4.0", true)]
    [InlineData("0.3.3", "v1.0.0", true)]
    [InlineData("0.3.3", "v0.3.3", false)]
    [InlineData("0.3.4", "v0.3.3", false)]
    [InlineData("0.3.3-beta", "v0.3.3", true)]
    public void CompareVersions_DetectsNewerReleasesAccurately(string current, string latest, bool expectedUpdate)
    {
        var result = AppVersionPolicy.CompareVersions(current, latest, "https://github.com/masazero/KazaWheel/releases/tag/" + latest);

        Assert.Equal(expectedUpdate, result.IsUpdateAvailable);
        Assert.StartsWith("v", result.CurrentVersion);
        Assert.StartsWith("v", result.LatestVersion);
        Assert.Contains("github.com/masazero/KazaWheel/releases", result.ReleaseUrl);
    }

    [Fact]
    public void CompareVersions_UsesDefaultReleasesUrl_WhenReleaseUrlMissing()
    {
        var result = AppVersionPolicy.CompareVersions("0.3.3", "v0.3.4", null);
        Assert.Equal(AppVersionPolicy.DefaultReleasesUrl, result.ReleaseUrl);
    }
}
