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
