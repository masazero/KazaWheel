using System.Text.Json;

namespace KazaWheel.Core;

/// <summary>
/// Serializes and deserializes KazaWheelSettings to/from JSON with clamping, normalization,
/// and graceful fallback to defaults on corrupt files. Transient pause state is never persisted.
/// </summary>
public static class SettingsSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private sealed class PersistedDto
    {
        public bool? EnableActivateOnWheel { get; set; }
        public bool? EnableFocusControlOnWheel { get; set; }
        public bool? EnableShiftHorizontalScroll { get; set; }
        public bool? EnableTaskbarVolumeScroll { get; set; }
        public bool? EnableTabSwitchOnWheel { get; set; }
        public bool? EnableTaskbarMiddleClickMute { get; set; }
        public bool? EnableVolumeOsd { get; set; }
        public bool? EnableTitleBarShiftClickTopMost { get; set; }
        public bool? InvertHorizontalScroll { get; set; }
        public bool? InvertTabSwitch { get; set; }
        public float? VolumeStepPercent { get; set; }
        public bool? UnmuteOnVolumeUp { get; set; }
        public List<string>? ExcludedProcesses { get; set; }
    }

    public static string Serialize(KazaWheelSettings settings)
    {
        var dto = new PersistedDto
        {
            EnableActivateOnWheel = settings.EnableActivateOnWheel,
            EnableFocusControlOnWheel = settings.EnableFocusControlOnWheel,
            EnableShiftHorizontalScroll = settings.EnableShiftHorizontalScroll,
            EnableTaskbarVolumeScroll = settings.EnableTaskbarVolumeScroll,
            EnableTabSwitchOnWheel = settings.EnableTabSwitchOnWheel,
            EnableTaskbarMiddleClickMute = settings.EnableTaskbarMiddleClickMute,
            EnableVolumeOsd = settings.EnableVolumeOsd,
            EnableTitleBarShiftClickTopMost = settings.EnableTitleBarShiftClickTopMost,
            InvertHorizontalScroll = settings.InvertHorizontalScroll,
            InvertTabSwitch = settings.InvertTabSwitch,
            VolumeStepPercent = Math.Clamp(settings.VolumeStepPercent, 1.0f, 25.0f),
            UnmuteOnVolumeUp = settings.UnmuteOnVolumeUp,
            ExcludedProcesses = [.. ExclusionPolicy.NormalizeList(settings.ExcludedProcesses)],
        };

        return JsonSerializer.Serialize(dto, Options);
    }

    public static KazaWheelSettings DeserializeOrDefault(string? json)
    {
        var defaults = new KazaWheelSettings();
        if (string.IsNullOrWhiteSpace(json))
        {
            return defaults;
        }

        try
        {
            var dto = JsonSerializer.Deserialize<PersistedDto>(json, Options);
            if (dto is null)
            {
                return defaults;
            }

            return new KazaWheelSettings(
                EnableActivateOnWheel: dto.EnableActivateOnWheel ?? defaults.EnableActivateOnWheel,
                EnableFocusControlOnWheel: dto.EnableFocusControlOnWheel ?? defaults.EnableFocusControlOnWheel,
                EnableShiftHorizontalScroll: dto.EnableShiftHorizontalScroll ?? defaults.EnableShiftHorizontalScroll,
                EnableTaskbarVolumeScroll: dto.EnableTaskbarVolumeScroll ?? defaults.EnableTaskbarVolumeScroll,
                EnableTabSwitchOnWheel: dto.EnableTabSwitchOnWheel ?? defaults.EnableTabSwitchOnWheel,
                EnableTaskbarMiddleClickMute: dto.EnableTaskbarMiddleClickMute ?? defaults.EnableTaskbarMiddleClickMute,
                EnableVolumeOsd: dto.EnableVolumeOsd ?? defaults.EnableVolumeOsd,
                EnableTitleBarShiftClickTopMost: dto.EnableTitleBarShiftClickTopMost ?? defaults.EnableTitleBarShiftClickTopMost,
                InvertHorizontalScroll: dto.InvertHorizontalScroll ?? defaults.InvertHorizontalScroll,
                InvertTabSwitch: dto.InvertTabSwitch ?? defaults.InvertTabSwitch,
                VolumeStepPercent: Math.Clamp(dto.VolumeStepPercent ?? defaults.VolumeStepPercent, 1.0f, 25.0f),
                UnmuteOnVolumeUp: dto.UnmuteOnVolumeUp ?? defaults.UnmuteOnVolumeUp,
                IsPaused: false,
                ExcludedProcesses: ExclusionPolicy.NormalizeList(dto.ExcludedProcesses));
        }
        catch (JsonException)
        {
            return defaults;
        }
    }
}
