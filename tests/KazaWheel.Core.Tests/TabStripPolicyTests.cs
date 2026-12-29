using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class TabStripPolicyTests
{
    [Theory]
    [InlineData("CabinetWClass", "", TabSwitchShortcut.CtrlTab)]
    [InlineData("Notepad", "", TabSwitchShortcut.CtrlTab)]
    [InlineData("CASCADIA_HOSTING_WINDOW_CLASS", "", TabSwitchShortcut.CtrlTab)]
    [InlineData("ApplicationFrameWindow", "", TabSwitchShortcut.CtrlTab)]
    [InlineData("Dialog", "SysTabControl32", TabSwitchShortcut.CtrlTab)]
    [InlineData("Chrome_WidgetWin_1", "", TabSwitchShortcut.CtrlPageUpDown)]
    [InlineData("MozillaWindowClass", "", TabSwitchShortcut.CtrlPageUpDown)]
    [InlineData("XLMAIN", "", TabSwitchShortcut.CtrlPageUpDown)]
    public void ResolveShortcut_SelectsBestShortcutPerAppClass(
        string rootClass, string childClass, TabSwitchShortcut expected)
    {
        Assert.Equal(expected, TabStripPolicy.ResolveShortcut(rootClass, childClass));
    }

    [Fact]
    public void ResolveDirection_MapsWheelDownToNextAndWheelUpToPrevious()
    {
        Assert.Equal(TabSwitchDirection.Next, TabStripPolicy.ResolveDirection(-120, invert: false));
        Assert.Equal(TabSwitchDirection.Previous, TabStripPolicy.ResolveDirection(120, invert: false));
        Assert.Equal(TabSwitchDirection.Previous, TabStripPolicy.ResolveDirection(-120, invert: true));
        Assert.Equal(TabSwitchDirection.Next, TabStripPolicy.ResolveDirection(120, invert: true));
    }

    [Fact]
    public void ComputeTabStripRect_UsesContainerRect_WhenThinTabBar()
    {
        var tabBar = new RectInt(0, 0, 1400, 42);
        var items = new[]
        {
            new RectInt(10, 4, 220, 40),
            new RectInt(220, 4, 430, 40),
        };

        var result = TabStripPolicy.ComputeTabStripRect(tabBar, items);

        Assert.Equal(tabBar, result);
    }

    [Fact]
    public void ComputeTabStripRect_UsesTabItemsUnion_WhenTabContainerWrapsContentPane()
    {
        // Classic Win32 SysTabControl32 / WPF TabControl encloses both headers and page body.
        var wholeTabControl = new RectInt(100, 100, 700, 600);
        var items = new[]
        {
            new RectInt(102, 102, 190, 128),
            new RectInt(190, 102, 280, 128),
            new RectInt(280, 102, 370, 128),
        };

        var result = TabStripPolicy.ComputeTabStripRect(wholeTabControl, items);

        Assert.Equal(new RectInt(102, 102, 370, 128), result);
    }

    [Theory]
    [InlineData("NetUIRibbonTab", "", "ホーム", true)]
    [InlineData("", "RibbonTabs", "リボン タブ", true)]
    [InlineData("TabStrip", "TabView", "タブ", false)]
    [InlineData("", "", "Google Chrome", false)]
    public void IsExcludedTabElement_SkipsOfficeRibbonTabs(
        string className, string automationId, string name, bool expectedExcluded)
    {
        Assert.Equal(expectedExcluded, TabStripPolicy.IsExcludedTabElement(className, automationId, name));
    }

    [Fact]
    public void IsPointOverAnyTabStrip_MatchesHitInsideAnyCachedRect()
    {
        var rects = new[]
        {
            new RectInt(0, 0, 1200, 42),
            new RectInt(100, 900, 500, 932),
        };

        Assert.True(TabStripPolicy.IsPointOverAnyTabStrip(new PointInt(300, 20), rects));
        Assert.True(TabStripPolicy.IsPointOverAnyTabStrip(new PointInt(250, 915), rects));
        Assert.False(TabStripPolicy.IsPointOverAnyTabStrip(new PointInt(300, 200), rects));
        Assert.False(TabStripPolicy.IsPointOverAnyTabStrip(new PointInt(300, 20), []));
    }
}
