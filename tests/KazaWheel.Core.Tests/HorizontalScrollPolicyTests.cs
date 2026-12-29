using KazaWheel.Core;
using Xunit;

namespace KazaWheel.Core.Tests;

public sealed class HorizontalScrollPolicyTests
{
    [Theory]
    [InlineData("XLMAIN", "EXCEL7", HorizontalScrollStrategy.ExcelCtrlShiftWheel)]
    [InlineData("XLMAIN", "NetUIHWND", HorizontalScrollStrategy.ExcelCtrlShiftWheel)]
    [InlineData("SomeWrapper", "EXCEL7", HorizontalScrollStrategy.ExcelCtrlShiftWheel)]
    [InlineData("Chrome_WidgetWin_1", "Chrome_RenderWidgetHostHWND", HorizontalScrollStrategy.StandardHWheel)]
    [InlineData("CabinetWClass", "DirectUIHWND", HorizontalScrollStrategy.StandardHWheel)]
    [InlineData("ApplicationFrameWindow", "Windows.UI.Core.CoreWindow", HorizontalScrollStrategy.StandardHWheel)]
    public void ResolveStrategy_SelectsExcelNativeScrollForExcelAndHWheelElsewhere(
        string rootClass, string childClass, HorizontalScrollStrategy expected)
    {
        Assert.Equal(expected, HorizontalScrollPolicy.ResolveStrategy(rootClass, childClass));
    }

    [Fact]
    public void ComputeDelta_HandlesStandardAndExcelDirectionsCorrectly()
    {
        // Standard HWHEEL: wheel down (-120) -> scroll right (+120)
        Assert.Equal(120, HorizontalScrollPolicy.ComputeDelta(-120, HorizontalScrollStrategy.StandardHWheel, invert: false));
        Assert.Equal(-120, HorizontalScrollPolicy.ComputeDelta(120, HorizontalScrollStrategy.StandardHWheel, invert: false));
        Assert.Equal(-120, HorizontalScrollPolicy.ComputeDelta(-120, HorizontalScrollStrategy.StandardHWheel, invert: true));

        // Excel Ctrl+Shift+Wheel: wheel down (-120) natively scrolls right in Excel
        Assert.Equal(-120, HorizontalScrollPolicy.ComputeDelta(-120, HorizontalScrollStrategy.ExcelCtrlShiftWheel, invert: false));
        Assert.Equal(120, HorizontalScrollPolicy.ComputeDelta(120, HorizontalScrollStrategy.ExcelCtrlShiftWheel, invert: false));
        Assert.Equal(120, HorizontalScrollPolicy.ComputeDelta(-120, HorizontalScrollStrategy.ExcelCtrlShiftWheel, invert: true));
    }
}
