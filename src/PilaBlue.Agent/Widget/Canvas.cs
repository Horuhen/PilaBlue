namespace PilaBlue.Agent.Widget;

/// <summary>A 32-bit premultiplied BGRA pixel buffer with the few primitives the widget needs.</summary>
internal sealed class Canvas
{
    public Canvas(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new byte[width * height * 4];
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    /// <summary>Overwrites every pixel with a premultiplied color.</summary>
    public void Clear(Rgb color, byte alpha)
    {
        var (b, g, r) = Premultiply(color, alpha);
        for (int i = 0; i < Pixels.Length; i += 4)
        {
            Pixels[i] = b;
            Pixels[i + 1] = g;
            Pixels[i + 2] = r;
            Pixels[i + 3] = alpha;
        }
    }

    public void FillRect(int x, int y, int w, int h, Rgb color)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w), y1 = Math.Min(Height, y + h);
        for (int py = y0; py < y1; py++)
        {
            for (int px = x0; px < x1; px++)
            {
                int i = ((py * Width) + px) * 4;
                Pixels[i] = color.B;
                Pixels[i + 1] = color.G;
                Pixels[i + 2] = color.R;
                Pixels[i + 3] = 255;
            }
        }
    }

    public void StrokeRect(int x, int y, int w, int h, int thickness, Rgb color)
    {
        FillRect(x, y, w, thickness, color);
        FillRect(x, y + h - thickness, w, thickness, color);
        FillRect(x, y, thickness, h, color);
        FillRect(x + w - thickness, y, thickness, h, color);
    }

    /// <summary>Anti-aliased filled rectangle with rounded corners.</summary>
    public void FillRoundedRect(int x, int y, int w, int h, double radius, Rgb color)
        => FillCoverage(x, y, w, h, color, (px, py) => InRoundedRect(px, py, x, y, w, h, radius));

    /// <summary>Anti-aliased rounded outline of the given thickness.</summary>
    public void StrokeRoundedRect(int x, int y, int w, int h, double radius, int thickness, Rgb color)
    {
        double inner = Math.Max(0, radius - thickness);
        FillCoverage(x, y, w, h, color, (px, py) =>
            InRoundedRect(px, py, x, y, w, h, radius)
            && !InRoundedRect(px, py, x + thickness, y + thickness, w - (2 * thickness), h - (2 * thickness), inner));
    }

    private const int Samples = 4; // 4×4 supersampling per pixel

    private void FillCoverage(int x, int y, int w, int h, Rgb color, Func<double, double, bool> inside)
    {
        int x0 = Math.Max(0, x), y0 = Math.Max(0, y);
        int x1 = Math.Min(Width, x + w), y1 = Math.Min(Height, y + h);
        for (int py = y0; py < y1; py++)
        {
            for (int px = x0; px < x1; px++)
            {
                int hits = 0;
                for (int sy = 0; sy < Samples; sy++)
                    for (int sx = 0; sx < Samples; sx++)
                        if (inside(px + ((sx + 0.5) / Samples), py + ((sy + 0.5) / Samples))) hits++;
                if (hits > 0) BlendPixel(((py * Width) + px) * 4, hits * 255 / (Samples * Samples), color);
            }
        }
    }

    private static bool InRoundedRect(double px, double py, double x, double y, double w, double h, double r)
    {
        if (w <= 0 || h <= 0 || px < x || py < y || px > x + w || py > y + h) return false;
        r = Math.Min(r, Math.Min(w, h) / 2);
        double dx = Math.Max(Math.Max(x + r - px, px - (x + w - r)), 0);
        double dy = Math.Max(Math.Max(y + r - py, py - (y + h - r)), 0);
        return (dx * dx) + (dy * dy) <= r * r;
    }

    private void BlendPixel(int i, int a, Rgb color)
    {
        int inv = 255 - a;
        Pixels[i] = (byte)(((color.B * a) + (Pixels[i] * inv)) / 255);
        Pixels[i + 1] = (byte)(((color.G * a) + (Pixels[i + 1] * inv)) / 255);
        Pixels[i + 2] = (byte)(((color.R * a) + (Pixels[i + 2] * inv)) / 255);
        Pixels[i + 3] = (byte)(a + (Pixels[i + 3] * inv / 255));
    }

    /// <summary>Composites <paramref name="color"/> through an 8-bit coverage mask (source-over).</summary>
    public void BlendMask(TextMask mask, int x, int y, Rgb color)
    {
        for (int my = 0; my < mask.Height; my++)
        {
            int py = y + my;
            if (py < 0 || py >= Height) continue;
            for (int mx = 0; mx < mask.Width; mx++)
            {
                int px = x + mx;
                if (px < 0 || px >= Width) continue;
                int a = mask.Coverage[(my * mask.Width) + mx];
                if (a == 0) continue;
                int i = ((py * Width) + px) * 4;
                int inv = 255 - a;
                Pixels[i] = (byte)(((color.B * a) + (Pixels[i] * inv)) / 255);
                Pixels[i + 1] = (byte)(((color.G * a) + (Pixels[i + 1] * inv)) / 255);
                Pixels[i + 2] = (byte)(((color.R * a) + (Pixels[i + 2] * inv)) / 255);
                Pixels[i + 3] = (byte)(a + (Pixels[i + 3] * inv / 255));
            }
        }
    }

    private static (byte B, byte G, byte R) Premultiply(Rgb c, byte a)
        => ((byte)(c.B * a / 255), (byte)(c.G * a / 255), (byte)(c.R * a / 255));
}

/// <summary>An opaque RGB color.</summary>
internal readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb White { get; } = new(0xFF, 0xFF, 0xFF);

    public static Rgb NearBlack { get; } = new(0x1B, 0x1B, 0x1B);

    /// <summary>Parses <c>#RRGGBB</c>; anything else yields gray.</summary>
    public static Rgb FromHex(string hex)
    {
        if (hex is not { Length: 7 } || hex[0] != '#' || !uint.TryParse(hex.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out uint v))
            return new Rgb(0x8B, 0x94, 0x9E);
        return new Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}
