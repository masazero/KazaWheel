using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class VolumeStepCalculatorTests
{
    [Fact]
    public void ComputeNextVolume_IncrementsAndDecrementsByStepPercent()
    {
        var up = VolumeStepCalculator.ComputeNextVolume(0.50f, isMuted: false, notches: 1.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.Equal(0.54f, up.NewVolume, precision: 4);
        Assert.False(up.ShouldUnmute);

        var down = VolumeStepCalculator.ComputeNextVolume(0.50f, isMuted: false, notches: -1.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.Equal(0.46f, down.NewVolume, precision: 4);
        Assert.False(down.ShouldUnmute);
    }

    [Fact]
    public void ComputeNextVolume_ClampsToZeroAndOne()
    {
        var max = VolumeStepCalculator.ComputeNextVolume(0.98f, isMuted: false, notches: 2.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.Equal(1.0f, max.NewVolume, precision: 4);

        var min = VolumeStepCalculator.ComputeNextVolume(0.02f, isMuted: false, notches: -2.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.Equal(0.0f, min.NewVolume, precision: 4);
    }

    [Fact]
    public void ComputeNextVolume_UnmutesOnlyWhenScrollingUpAndMuted()
    {
        var upMuted = VolumeStepCalculator.ComputeNextVolume(0.30f, isMuted: true, notches: 1.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.True(upMuted.ShouldUnmute);
        Assert.Equal(0.34f, upMuted.NewVolume, precision: 4);

        var downMuted = VolumeStepCalculator.ComputeNextVolume(0.30f, isMuted: true, notches: -1.0f, stepPercent: 4.0f, unmuteOnVolumeUp: true);
        Assert.False(downMuted.ShouldUnmute);
    }
}
