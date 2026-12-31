using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class ExclusionPolicyTests
{
    [Theory]
    [InlineData("mstsc.exe", "mstsc.exe")]
    [InlineData("  MSTSC  ", "mstsc.exe")]
    [InlineData(@"C:\Windows\System32\mstsc.exe", "mstsc.exe")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void NormalizeProcessName_CleansPathWhitespaceAndExtension(string? input, string expected)
    {
        Assert.Equal(expected, ExclusionPolicy.NormalizeProcessName(input));
    }

    [Fact]
    public void IsExcluded_MatchesCaseInsensitivelyWithOrWithoutExeExtension()
    {
        string[] list = ["mstsc.exe", "Valorant-Win64-Shipping", @"C:\Apps\Blender.exe"];

        Assert.True(ExclusionPolicy.IsExcluded("MSTSC.EXE", list));
        Assert.True(ExclusionPolicy.IsExcluded("mstsc", list));
        Assert.True(ExclusionPolicy.IsExcluded("valorant-win64-shipping.exe", list));
        Assert.True(ExclusionPolicy.IsExcluded("blender.exe", list));
        Assert.False(ExclusionPolicy.IsExcluded("chrome.exe", list));
        Assert.False(ExclusionPolicy.IsExcluded(null, list));
        Assert.False(ExclusionPolicy.IsExcluded("mstsc.exe", []));
    }
}
