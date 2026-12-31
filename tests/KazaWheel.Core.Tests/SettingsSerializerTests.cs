using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class SettingsSerializerTests
{
    [Fact]
    public void RoundTrip_PreservesAllUserSettingsAndClearsTransientPause()
    {
        var original = new KazaWheelSettings(
            EnableActivateOnWheel: false,
            EnableFocusControlOnWheel: true,
            EnableShiftHorizontalScroll: true,
            EnableTaskbarVolumeScroll: true,
            EnableTabSwitchOnWheel: false,
            EnableTaskbarMiddleClickMute: true,
            EnableVolumeOsd: false,
            EnableTitleBarShiftClickTopMost: true,
            InvertHorizontalScroll: true,
            InvertTabSwitch: true,
            VolumeStepPercent: 5.0f,
            UnmuteOnVolumeUp: false,
            IsPaused: true,
            ExcludedProcesses: ["  MSTSC ", "blender.exe", "mstsc.exe"]);

        var json = SettingsSerializer.Serialize(original);
        var loaded = SettingsSerializer.DeserializeOrDefault(json);

        Assert.False(loaded.EnableActivateOnWheel);
        Assert.True(loaded.EnableFocusControlOnWheel);
        Assert.False(loaded.EnableTabSwitchOnWheel);
        Assert.True(loaded.EnableTaskbarMiddleClickMute);
        Assert.False(loaded.EnableVolumeOsd);
        Assert.True(loaded.EnableTitleBarShiftClickTopMost);
        Assert.True(loaded.InvertHorizontalScroll);
        Assert.True(loaded.InvertTabSwitch);
        Assert.Equal(5.0f, loaded.VolumeStepPercent);
        Assert.False(loaded.UnmuteOnVolumeUp);
        // Transient pause should never persist across restarts.
        Assert.False(loaded.IsPaused);
        Assert.Equal(["blender.exe", "mstsc.exe"], loaded.ExcludedProcesses);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{ broken json")]
    [InlineData("null")]
    public void DeserializeOrDefault_ReturnsSafeDefaults_OnInvalidJson(string badJson)
    {
        var loaded = SettingsSerializer.DeserializeOrDefault(badJson);
        Assert.True(loaded.EnableActivateOnWheel);
        Assert.Equal(4.0f, loaded.VolumeStepPercent);
        Assert.Empty(loaded.ExcludedProcesses);
    }

    [Fact]
    public void DeserializeOrDefault_ClampsOutOfRangeVolumeStep()
    {
        var tooHigh = SettingsSerializer.DeserializeOrDefault("""{"VolumeStepPercent": 999}""");
        Assert.Equal(25.0f, tooHigh.VolumeStepPercent);

        var tooLow = SettingsSerializer.DeserializeOrDefault("""{"VolumeStepPercent": 0}""");
        Assert.Equal(1.0f, tooLow.VolumeStepPercent);
    }
}
