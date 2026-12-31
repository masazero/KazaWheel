namespace KazaWheel.Core;

public enum HorizontalScrollStrategy
{
    StandardHWheel,
    ExcelCtrlShiftWheel,
}

public enum TabSwitchShortcut
{
    CtrlPageUpDown,
    CtrlTab,
}

public enum TabSwitchDirection
{
    Previous,
    Next,
}

public sealed record TabSwitchCommand(TabSwitchDirection Direction, TabSwitchShortcut Shortcut);

public readonly record struct PointInt(int X, int Y);

public readonly record struct RectInt(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    public bool IsEmpty => Width == 0 || Height == 0;

    public bool Contains(PointInt point) =>
        !IsEmpty &&
        point.X >= Left &&
        point.X < Right &&
        point.Y >= Top &&
        point.Y < Bottom;
}

public sealed record WindowCandidate(
    nint Handle,
    string ClassName,
    bool IsVisible,
    bool IsCloaked,
    bool IsDisabled,
    bool HasNoActivateStyle,
    bool IsForeground,
    nint RawChildHandle = 0,
    string RawChildClassName = "");

public sealed record WheelInput(
    PointInt Cursor,
    int WheelDelta,
    bool IsShiftDown,
    bool IsCtrlDown,
    bool IsAltDown,
    bool IsInjected,
    bool IsOverTaskbar,
    WindowCandidate? WindowUnderCursor,
    bool IsOverTabStrip = false,
    string? ProcessName = null);

public sealed record KazaWheelSettings(
    bool EnableActivateOnWheel = true,
    bool EnableFocusControlOnWheel = true,
    bool EnableShiftHorizontalScroll = true,
    bool EnableTaskbarVolumeScroll = true,
    bool EnableTabSwitchOnWheel = true,
    bool EnableTaskbarMiddleClickMute = true,
    bool EnableVolumeOsd = true,
    bool EnableTitleBarShiftClickTopMost = true,
    bool InvertHorizontalScroll = false,
    bool InvertTabSwitch = false,
    float VolumeStepPercent = 4.0f,
    bool UnmuteOnVolumeUp = true,
    bool IsPaused = false,
    IReadOnlyList<string>? ExcludedProcesses = null)
{
    public IReadOnlyList<string> ExcludedProcesses { get; init; } = ExcludedProcesses ?? Array.Empty<string>();
}

public sealed record WheelDecision(
    bool SuppressOriginalWheel,
    nint? ActivateWindowHandle,
    int? InjectHorizontalDelta,
    float? VolumeNotches,
    HorizontalScrollStrategy HorizontalStrategy = HorizontalScrollStrategy.StandardHWheel,
    PointInt? FocusControlAtPoint = null,
    nint? FocusChildWindowHandle = null,
    string? FocusChildClassName = null,
    TabSwitchCommand? TabSwitch = null)
{
    public static readonly WheelDecision PassThrough = new(false, null, null, null);
}

public sealed record MouseButtonDecision(
    bool SuppressClick,
    bool ToggleMasterMute = false,
    nint? ToggleTopMostWindowHandle = null)
{
    public static readonly MouseButtonDecision PassThrough = new(false);
}
