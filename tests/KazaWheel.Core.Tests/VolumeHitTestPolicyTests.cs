using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class VolumeHitTestPolicyTests
{
    [Fact]
    public void ComputeExpandedHitRect_WidensWithoutOverlappingNeighbors()
    {
        var volumeRect = new RectInt(Left: 1750, Top: 1032, Right: 1774, Bottom: 1080);
        var leftNeighbor = new RectInt(Left: 1720, Top: 1032, Right: 1746, Bottom: 1080); // 4px gap
        var rightNeighbor = new RectInt(Left: 1780, Top: 1032, Right: 1850, Bottom: 1080); // 6px gap

        var expanded = VolumeHitTestPolicy.ComputeExpandedHitRect(volumeRect, [leftNeighbor, rightNeighbor]);

        // Short side = 24, quarter = 6. Left clamped to leftNeighbor.Right (1746), right expanded by 6 to 1780.
        Assert.Equal(1746, expanded.Left);
        Assert.Equal(1780, expanded.Right);
        Assert.Equal(1032, expanded.Top);
        Assert.Equal(1080, expanded.Bottom);
    }

    [Fact]
    public void IsPointOverVolumeIcon_ChecksExpandedBoundsInclusively()
    {
        var rect = new RectInt(1746, 1032, 1780, 1080);

        Assert.True(VolumeHitTestPolicy.IsPointOverVolumeIcon(new PointInt(1746, 1050), rect));
        Assert.True(VolumeHitTestPolicy.IsPointOverVolumeIcon(new PointInt(1779, 1079), rect));
        Assert.False(VolumeHitTestPolicy.IsPointOverVolumeIcon(new PointInt(1745, 1050), rect));
        Assert.False(VolumeHitTestPolicy.IsPointOverVolumeIcon(new PointInt(1780, 1050), rect));
        Assert.False(VolumeHitTestPolicy.IsPointOverVolumeIcon(new PointInt(1760, 1050), null));
    }

    [Theory]
    [InlineData("SystemTray.OmniButtonRight", "SystemTrayIcon", "")]
    [InlineData("SystemTray.OmniButtonRight", "", "")]
    [InlineData("", "ControlCenterButton", "クイック設定")]
    [InlineData("SystemTray.NormalButton", "SystemTrayIcon", "スピーカー: 48%")]
    [InlineData("Button", "VolumeButton", "Volume: 60%")]
    [InlineData("Button", "", "音量: ミュート")]
    public void IsVolumeElementMatch_MatchesWin11AndLocalizedVolumeElements(
        string className, string automationId, string name)
    {
        Assert.True(VolumeHitTestPolicy.IsVolumeElementMatch(className, automationId, name));
    }

    [Theory]
    [InlineData("SystemTray.ClockButton", "SystemTrayIcon", "18:30 2026/12/29")]
    [InlineData("Taskbar.TaskListButton", "Appid: Chrome", "Google Chrome")]
    [InlineData("SystemTray.NormalButton", "SystemTrayIcon", "ネットワーク: インターネット アクセス")]
    public void IsVolumeElementMatch_RejectsUnrelatedTaskbarElements(
        string className, string automationId, string name)
    {
        Assert.False(VolumeHitTestPolicy.IsVolumeElementMatch(className, automationId, name));
    }
}
