namespace KazaWheel.Core;

/// <summary>
/// Identifies the Windows 11 taskbar volume / quick-settings icon via UI Automation attributes
/// and computes a slightly padded hit-test rectangle that never encroaches on neighboring tray buttons.
/// </summary>
public static class VolumeHitTestPolicy
{
    private static readonly string[] VolumeNameKeywords =
    [
        "音量",
        "スピーカー",
        "サウンド",
        "オーディオ",
        "ミュート",
        "Volume",
        "Speaker",
        "Audio",
        "Sound",
        "Muted",
    ];

    public static bool IsVolumeElementMatch(string? className, string? automationId, string? name)
    {
        if (string.Equals(className, "SystemTray.OmniButtonRight", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(automationId, "ControlCenterButton", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(automationId, "VolumeButton", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            foreach (var keyword in VolumeNameKeywords)
            {
                if (name.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static RectInt ComputeExpandedHitRect(RectInt buttonRect, IReadOnlyList<RectInt> neighborRects)
    {
        if (buttonRect.IsEmpty)
        {
            return buttonRect;
        }

        var shortSide = Math.Min(buttonRect.Width, buttonRect.Height);
        var pad = Math.Clamp(shortSide / 4, 2, 12);

        var left = buttonRect.Left - pad;
        var right = buttonRect.Right + pad;

        foreach (var neighbor in neighborRects)
        {
            if (neighbor.IsEmpty || neighbor == buttonRect)
            {
                continue;
            }

            // Only clamp against neighbors on the same horizontal band.
            if (neighbor.Bottom <= buttonRect.Top || neighbor.Top >= buttonRect.Bottom)
            {
                continue;
            }

            if (neighbor.Right <= buttonRect.Left)
            {
                left = Math.Max(left, neighbor.Right);
            }

            if (neighbor.Left >= buttonRect.Right)
            {
                right = Math.Min(right, neighbor.Left);
            }
        }

        return new RectInt(left, buttonRect.Top, right, buttonRect.Bottom);
    }

    public static bool IsPointOverVolumeIcon(PointInt cursor, RectInt? cachedHitRect) =>
        cachedHitRect.HasValue && cachedHitRect.Value.Contains(cursor);
}
