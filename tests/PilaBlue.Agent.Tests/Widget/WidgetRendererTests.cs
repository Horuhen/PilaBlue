using PilaBlue.Agent.Widget;
using PilaBlue.Core.Devices;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Agent.Tests.Widget;

public class WidgetRendererTests
{
    private static IReadOnlyList<TrackedDevice> Devices(params int[] percents)
    {
        var reg = new DeviceRegistry(new DeviceState());
        var s = new AppSettings();
        for (int i = 0; i < percents.Length; i++)
            reg.Apply(new BatteryReading($"dev{i}", $"Device {i}", DeviceKind.Mouse, percents[i], null, true), true, s);
        return reg.WidgetDevices;
    }

    [Theory]
    [InlineData(IconStyle.BatteryWithPercent)]
    [InlineData(IconStyle.IconOnly)]
    [InlineData(IconStyle.NumberOnly)]
    public void MeasureWidth_GrowsWithDeviceCount(IconStyle style)
    {
        var s = new AppSettings { IconStyle = style };
        Assert.True(WidgetRenderer.MeasureWidth(2, s, 96) > WidgetRenderer.MeasureWidth(1, s, 96));
    }

    [Fact]
    public void MeasureWidth_ScalesWithDpi()
    {
        var s = new AppSettings();
        int at96 = WidgetRenderer.MeasureWidth(2, s, 96);
        int at144 = WidgetRenderer.MeasureWidth(2, s, 144);
        Assert.InRange(at144, at96 * 3 / 2 - 2, at96 * 3 / 2 + 2);
    }

    [Fact]
    public void MeasureWidth_DoesNotDependOnPercent()
        => Assert.Equal(
            WidgetRenderer.Render(Devices(5), new AppSettings(), 96, 48, false).Width,
            WidgetRenderer.Render(Devices(100), new AppSettings(), 96, 48, false).Width);

    [Fact]
    public void Render_FrameMatchesMeasuredSize()
    {
        var s = new AppSettings();
        var f = WidgetRenderer.Render(Devices(80, 30), s, 120, 60, lightTaskbar: false);
        Assert.Equal(WidgetRenderer.MeasureWidth(2, s, 120), f.Width);
        Assert.Equal(60, f.Height);
        Assert.Equal(f.Width * f.Height * 4, f.Bgra.Length);
    }

    [Fact]
    public void Render_IconOnly_PaintsGlyphInLevelColor()
    {
        var f = WidgetRenderer.Render(Devices(10), new AppSettings { IconStyle = IconStyle.IconOnly }, 192, 96, false);
        Assert.True(CountOpaque(f, 0xE5, 0x53, 0x4B) > 0, "expected the device glyph in low-battery red");
        Assert.Equal(0, CountOpaque(f, 0xFF, 0xFF, 0xFF));
    }

    [Fact]
    public void MeasureWidth_IconOnly_IsNarrowest()
    {
        var s = new AppSettings();
        int iconOnly = WidgetRenderer.MeasureWidth(1, new AppSettings { IconStyle = IconStyle.IconOnly }, 96);
        Assert.True(iconOnly < WidgetRenderer.MeasureWidth(1, s, 96));
        Assert.True(iconOnly < WidgetRenderer.MeasureWidth(1, new AppSettings { IconStyle = IconStyle.NumberOnly }, 96));
    }

    [Fact]
    public void Render_BatteryWithPercent_OutlineUsesLevelColor()
    {
        var f = WidgetRenderer.Render(Devices(90), new AppSettings(), 96, 48, false);
        Assert.True(CountOpaque(f, 0x2E, 0xA0, 0x43) > 0, "expected high-battery green outline");
    }

    [Fact]
    public void Render_LightTaskbar_UsesDarkForeground()
    {
        var f = WidgetRenderer.Render(Devices(90), new AppSettings(), 96, 48, lightTaskbar: true);
        Assert.Equal(0, CountOpaque(f, 0xFF, 0xFF, 0xFF));
    }

    [Fact]
    public void Render_EveryPixelIsHitTestable()
    {
        // Fully transparent pixels of a layered window let clicks fall through to the taskbar.
        var f = WidgetRenderer.Render(Devices(50), new AppSettings(), 96, 48, false);
        for (int i = 3; i < f.Bgra.Length; i += 4) Assert.True(f.Bgra[i] > 0);
    }

    [Fact]
    public void Render_NoDevices_ReturnsZeroWidth()
    {
        var f = WidgetRenderer.Render([], new AppSettings(), 96, 48, false);
        Assert.Equal(0, f.Width);
        Assert.Empty(f.Bgra);
    }

    private static int CountOpaque(WidgetFrame f, byte r, byte g, byte b)
    {
        int n = 0;
        for (int i = 0; i < f.Bgra.Length; i += 4)
            if (f.Bgra[i + 3] == 255 && f.Bgra[i + 2] == r && f.Bgra[i + 1] == g && f.Bgra[i] == b) n++;
        return n;
    }
}
