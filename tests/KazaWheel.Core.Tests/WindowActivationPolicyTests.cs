using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class WindowActivationPolicyTests
{
    [Fact]
    public void ShouldActivate_ReturnsTrue_ForInactiveUwpStoreAppFrame()
    {
        var candidate = new WindowCandidate(
            Handle: 0x1001,
            ClassName: "ApplicationFrameWindow",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: false);

        Assert.True(WindowActivationPolicy.ShouldActivate(candidate));
    }

    [Fact]
    public void ShouldActivate_ReturnsTrue_ForInactiveWinUi3Window()
    {
        var candidate = new WindowCandidate(
            Handle: 0x1002,
            ClassName: "WinUIDesktopWin32WindowClass",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: false);

        Assert.True(WindowActivationPolicy.ShouldActivate(candidate));
    }

    [Fact]
    public void ShouldActivate_ReturnsFalse_WhenAlreadyForeground()
    {
        var candidate = new WindowCandidate(
            Handle: 0x1003,
            ClassName: "Chrome_WidgetWin_1",
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: true);

        Assert.False(WindowActivationPolicy.ShouldActivate(candidate));
    }

    [Theory]
    [InlineData("Shell_TrayWnd")]
    [InlineData("Shell_SecondaryTrayWnd")]
    [InlineData("Progman")]
    [InlineData("WorkerW")]
    [InlineData("Windows.UI.Core.CoreWindow")]
    [InlineData("NotifyIconOverflowWindow")]
    [InlineData("TopLevelWindowForOverflowXamlIsland")]
    [InlineData("XamlExplorerHostIslandWindow")]
    [InlineData("tooltips_class32")]
    [InlineData("#32768")]
    public void ShouldActivate_ReturnsFalse_ForShellAndTransientClasses(string className)
    {
        var candidate = new WindowCandidate(
            Handle: 0x2001,
            ClassName: className,
            IsVisible: true,
            IsCloaked: false,
            IsDisabled: false,
            HasNoActivateStyle: false,
            IsForeground: false);

        Assert.False(WindowActivationPolicy.ShouldActivate(candidate));
    }

    [Fact]
    public void ShouldActivate_ReturnsFalse_WhenCloakedOrInvisibleOrDisabledOrNoActivate()
    {
        Assert.False(WindowActivationPolicy.ShouldActivate(null));
        Assert.False(WindowActivationPolicy.ShouldActivate(new WindowCandidate(0, "Notepad", true, false, false, false, false)));
        Assert.False(WindowActivationPolicy.ShouldActivate(new WindowCandidate(1, "Notepad", false, false, false, false, false)));
        Assert.False(WindowActivationPolicy.ShouldActivate(new WindowCandidate(1, "ApplicationFrameWindow", true, true, false, false, false)));
        Assert.False(WindowActivationPolicy.ShouldActivate(new WindowCandidate(1, "Notepad", true, false, true, false, false)));
        Assert.False(WindowActivationPolicy.ShouldActivate(new WindowCandidate(1, "Notepad", true, false, false, true, false)));
    }
}
