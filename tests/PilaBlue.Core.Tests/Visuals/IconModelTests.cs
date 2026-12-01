using PilaBlue.Core.Settings;
using PilaBlue.Core.Visuals;

namespace PilaBlue.Core.Tests.Visuals;

public class IconModelTests
{
    [Theory]
    [InlineData(100, "#2EA043")]
    [InlineData(51, "#2EA043")]
    [InlineData(50, "#D29922")]
    [InlineData(21, "#D29922")]
    [InlineData(20, "#E5534B")]
    [InlineData(0, "#E5534B")]
    public void Color_FollowsDefaultThresholds(int p, string hex)
        => Assert.Equal(hex, IconModel.Compute(p, false, new AppSettings()).ColorHex);

    [Fact]
    public void Charging_OverridesLevelColor()
        => Assert.Equal("#3B82F6", IconModel.Compute(10, true, new AppSettings()).ColorHex);

    [Fact]
    public void ChargingUnknown_UsesLevelColor()
        => Assert.Equal("#E5534B", IconModel.Compute(10, null, new AppSettings()).ColorHex);

    [Fact]
    public void UnknownPercent_IsGrayWithQuestionMark()
    {
        var v = IconModel.Compute(null, null, new AppSettings());
        Assert.Equal("#8B949E", v.ColorHex);
        Assert.Equal("?", v.Text);
        Assert.Equal(0, v.FillFraction);
    }

    [Fact]
    public void BatteryWithPercent_HasTextAndColorsOutline()
    {
        var v = IconModel.Compute(42, false, new AppSettings { IconStyle = IconStyle.BatteryWithPercent });
        Assert.True(v.DrawBattery);
        Assert.Equal("42", v.Text);
        Assert.Equal(IconColorTarget.Outline, v.ColorTarget);
        Assert.Equal(0.42, v.FillFraction, 3);
    }

    [Fact]
    public void IconOnly_ColorsTheDeviceGlyphOnly()
    {
        // "Icon only" = just the device's own icon (e.g. the mouse), painted in the level color.
        var v = IconModel.Compute(42, false, new AppSettings { IconStyle = IconStyle.IconOnly });
        Assert.False(v.DrawBattery);
        Assert.Null(v.Text);
        Assert.Equal(IconColorTarget.Glyph, v.ColorTarget);
        Assert.Equal("#D29922", v.ColorHex);
    }

    [Fact]
    public void NumberOnly_HasNoBattery()
    {
        var v = IconModel.Compute(42, false, new AppSettings { IconStyle = IconStyle.NumberOnly });
        Assert.False(v.DrawBattery);
        Assert.Equal("42", v.Text);
        Assert.Equal(IconColorTarget.Text, v.ColorTarget);
    }

    [Fact]
    public void Hundred_TextIs100_Fill1()
    {
        var v = IconModel.Compute(100, false, new AppSettings());
        Assert.Equal("100", v.Text);
        Assert.Equal(1.0, v.FillFraction);
    }

    [Theory]
    [InlineData(150, 1.0)]
    [InlineData(-3, 0.0)]
    public void OutOfRangePercent_IsClamped(int p, double fill)
        => Assert.Equal(fill, IconModel.Compute(p, false, new AppSettings()).FillFraction);

    [Fact]
    public void CustomThresholdsAndColors_AreRespected()
    {
        var s = new AppSettings { HighThreshold = 70, LowThreshold = 30 };
        s.Colors.Low = "#000000";
        s.Colors.Medium = "#111111";
        Assert.Equal("#000000", IconModel.Compute(30, false, s).ColorHex);
        Assert.Equal("#111111", IconModel.Compute(70, false, s).ColorHex);
    }
}
