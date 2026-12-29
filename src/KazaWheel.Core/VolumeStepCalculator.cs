namespace KazaWheel.Core;

public static class VolumeStepCalculator
{
    public const int WheelDeltaUnit = 120;

    public static (float NewVolume, bool ShouldUnmute) ComputeNextVolume(
        float currentVolume,
        bool isMuted,
        float notches,
        float stepPercent,
        bool unmuteOnVolumeUp)
    {
        var clampedCurrent = Math.Clamp(currentVolume, 0.0f, 1.0f);
        var stepScalar = Math.Clamp(stepPercent, 1.0f, 25.0f) / 100.0f;
        var rawNext = clampedCurrent + (notches * stepScalar);
        var rounded = (float)Math.Round(Math.Clamp(rawNext, 0.0f, 1.0f), 4);
        var shouldUnmute = isMuted && unmuteOnVolumeUp && notches > 0;
        return (rounded, shouldUnmute);
    }
}
