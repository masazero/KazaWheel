using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class ControlFocusPolicyTests
{
    [Theory]
    [InlineData("ControlType.Edit")]
    [InlineData("ControlType.Document")]
    [InlineData("ControlType.ComboBox")]
    [InlineData("ControlType.DataGrid")]
    [InlineData("ControlType.Table")]
    [InlineData("ControlType.List")]
    [InlineData("ControlType.Tree")]
    public void IsFocusableControlType_ReturnsTrue_ForInputAndScrollableViews(string controlType)
    {
        Assert.True(ControlFocusPolicy.IsFocusableControlType(controlType));
    }

    [Theory]
    [InlineData("ControlType.Button")]
    [InlineData("ControlType.MenuItem")]
    [InlineData("ControlType.TabItem")]
    [InlineData("ControlType.Hyperlink")]
    [InlineData("ControlType.ToolBar")]
    [InlineData("ControlType.TitleBar")]
    [InlineData("")]
    [InlineData(null)]
    public void IsFocusableControlType_ReturnsFalse_ForChromeAndButtons(string? controlType)
    {
        Assert.False(ControlFocusPolicy.IsFocusableControlType(controlType));
    }

    [Theory]
    [InlineData("Edit")]
    [InlineData("RichEdit20W")]
    [InlineData("RICHEDIT50W")]
    [InlineData("EXCEL<")]
    [InlineData("EXCEL7")]
    [InlineData("ComboBox")]
    [InlineData("SysListView32")]
    [InlineData("SysTreeView32")]
    [InlineData("Scintilla")]
    public void IsFocusableWin32ChildClass_MatchesKnownInputAndPaneClasses(string className)
    {
        Assert.True(ControlFocusPolicy.IsFocusableWin32ChildClass(className));
    }

    [Theory]
    [InlineData("Button")]
    [InlineData("Static")]
    [InlineData("ToolbarWindow32")]
    [InlineData("NetUIHWND")]
    public void IsFocusableWin32ChildClass_RejectsNonInputWin32Classes(string className)
    {
        Assert.False(ControlFocusPolicy.IsFocusableWin32ChildClass(className));
    }

    [Fact]
    public void ShouldSkipThrottledFocus_SkipsNearbyPointWithinCooldown()
    {
        var last = new PointInt(300, 120);
        Assert.True(ControlFocusPolicy.ShouldSkipThrottledFocus(new PointInt(305, 125), last, elapsedMs: 100));
        Assert.False(ControlFocusPolicy.ShouldSkipThrottledFocus(new PointInt(305, 125), last, elapsedMs: 250));
        Assert.False(ControlFocusPolicy.ShouldSkipThrottledFocus(new PointInt(340, 120), last, elapsedMs: 50));
    }
}
