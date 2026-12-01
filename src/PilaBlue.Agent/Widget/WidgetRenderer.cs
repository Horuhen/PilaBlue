using PilaBlue.Core.Devices;
using PilaBlue.Core.Settings;
using PilaBlue.Core.Visuals;

namespace PilaBlue.Agent.Widget;

/// <summary>A rendered widget: premultiplied BGRA, top-down, ready for <c>UpdateLayeredWindow</c>.</summary>
internal sealed record WidgetFrame(int Width, int Height, byte[] Bgra);

/// <summary>Draws the widget: one segment per device (glyph + battery/number).</summary>
internal static class WidgetRenderer
{
    // Layout in logical pixels (96 dpi).
    private const int Padding = 6;
    private const int DeviceGap = 10;
    private const int GlyphSize = 16;
    private const int GlyphGap = 4;
    private const int BodyWide = 30, BodyWideHeight = 15;     // battery with percent inside
    private const int BodyNarrow = 22, BodyNarrowHeight = 12; // icon only
    private const int TipWidth = 2;
    private const int NumberBox = 34;

    private const string IconFont = "Segoe Fluent Icons";
    private const string TextFont = "Segoe UI Variable Small";

    /// <summary>Barely visible background so the whole widget receives clicks.</summary>
    private const byte HitTestAlpha = 1;
    private const byte HoverAlpha = 0x22;

    public static int MeasureWidth(int deviceCount, AppSettings settings, uint dpi)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (deviceCount <= 0) return 0;
        int logical = (2 * Padding) + (deviceCount * SegmentWidth(settings.IconStyle)) + ((deviceCount - 1) * DeviceGap);
        return Scale(logical, dpi);
    }

    public static WidgetFrame Render(IReadOnlyList<TrackedDevice> devices, AppSettings settings, uint dpi, int barHeightPx, bool lightTaskbar, bool hover = false)
    {
        ArgumentNullException.ThrowIfNull(devices);
        ArgumentNullException.ThrowIfNull(settings);
        int width = MeasureWidth(devices.Count, settings, dpi);
        if (width == 0 || barHeightPx <= 0) return new WidgetFrame(0, 0, []);

        var canvas = new Canvas(width, barHeightPx);
        var fg = lightTaskbar ? Rgb.NearBlack : Rgb.White;
        canvas.Clear(lightTaskbar ? Rgb.NearBlack : Rgb.White, hover ? HoverAlpha : HitTestAlpha);

        int x = Scale(Padding, dpi);
        foreach (var device in devices)
        {
            DrawSegment(canvas, device, settings, dpi, x, fg);
            x += Scale(SegmentWidth(settings.IconStyle) + DeviceGap, dpi);
        }

        return new WidgetFrame(canvas.Width, canvas.Height, canvas.Pixels);
    }

    private static int SegmentWidth(IconStyle style) => GlyphSize + GlyphGap + style switch
    {
        IconStyle.IconOnly => BodyNarrow + TipWidth,
        IconStyle.NumberOnly => NumberBox,
        _ => BodyWide + TipWidth,
    };

    private static void DrawSegment(Canvas c, TrackedDevice d, AppSettings s, uint dpi, int x, Rgb fg)
    {
        int mid = c.Height / 2;

        var glyph = TextMask.Get(Glyph(d.Kind), IconFont, Scale(GlyphSize, dpi), 400);
        c.BlendMask(glyph, x + ((Scale(GlyphSize, dpi) - glyph.Width) / 2), mid - (glyph.Height / 2), fg);
        x += Scale(GlyphSize + GlyphGap, dpi);

        var v = IconModel.Compute(d.Percent, d.IsCharging, s);
        var level = Rgb.FromHex(v.ColorHex);
        int stroke = Math.Max(1, (int)Math.Round(dpi / 96.0));

        if (!v.DrawBattery)
        {
            var mask = TextMask.Get((v.Text ?? "?") + "%", TextFont, Scale(13, dpi), 600);
            c.BlendMask(mask, x, mid - (mask.Height / 2), level);
            return;
        }

        bool wide = s.IconStyle == IconStyle.BatteryWithPercent;
        int bw = Scale(wide ? BodyWide : BodyNarrow, dpi);
        int bh = Scale(wide ? BodyWideHeight : BodyNarrowHeight, dpi);
        int by = mid - (bh / 2);
        var outline = v.ColorTarget == IconColorTarget.Outline ? level : fg;

        // Rounded body (radius ~30% of its height), a rounded tip, and a rounded inner fill.
        double radius = bh * 0.3;
        c.StrokeRoundedRect(x, by, bw, bh, radius, stroke, outline);
        int tipH = bh / 2, tipW = Scale(TipWidth, dpi);
        c.FillRoundedRect(x + bw + Math.Max(1, stroke / 2), mid - (tipH / 2), tipW, tipH, tipW * 0.6, outline);

        if (v.ColorTarget == IconColorTarget.Fill)
        {
            int inset = stroke * 2;
            int innerW = bw - (2 * inset);
            int fillW = (int)Math.Round(innerW * v.FillFraction);
            if (fillW > 0) c.FillRoundedRect(x + inset, by + inset, fillW, bh - (2 * inset), Math.Max(1, radius - inset), level);
        }
        else if (v.Text is not null)
        {
            var mask = TextMask.Get(v.Text, TextFont, Scale(11, dpi), 700);
            c.BlendMask(mask, x + ((bw - mask.Width) / 2), mid - (mask.Height / 2), fg);
        }
    }

    private static string Glyph(DeviceKind kind) => kind switch
    {
        DeviceKind.Mouse => "",
        DeviceKind.Keyboard => "",
        DeviceKind.Headset => "",
        DeviceKind.Gamepad => "",
        _ => "",
    };

    private static int Scale(int logical, uint dpi) => (int)Math.Round(logical * dpi / 96.0);
}
