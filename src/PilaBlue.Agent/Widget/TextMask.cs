using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace PilaBlue.Agent.Widget;

/// <summary>Grayscale anti-aliased coverage of a piece of text, rendered with GDI.</summary>
internal sealed class TextMask
{
    private const int MaxCacheEntries = 128;
    private static readonly Dictionary<(string, string, int, int), TextMask> cache = [];

    private TextMask(int width, int height, byte[] coverage)
    {
        Width = width;
        Height = height;
        Coverage = coverage;
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Coverage { get; }

    /// <summary>Renders <paramref name="text"/> (cached). <paramref name="pixelHeight"/> is the em height in pixels.</summary>
    public static TextMask Get(string text, string face, int pixelHeight, int weight)
    {
        var key = (text, face, pixelHeight, weight);
        if (cache.TryGetValue(key, out var hit)) return hit;
        if (cache.Count >= MaxCacheEntries) cache.Clear();
        var mask = Render(text, face, pixelHeight, weight);
        cache[key] = mask;
        return mask;
    }

    private static unsafe TextMask Render(string text, string face, int pixelHeight, int weight)
    {
        var lf = new LOGFONTW
        {
            lfHeight = -pixelHeight,
            lfWeight = weight,
            lfQuality = FONT_QUALITY.ANTIALIASED_QUALITY,
        };
        lf.lfFaceName = face;

        var screen = PInvoke.GetDC(HWND.Null);
        var dc = PInvoke.CreateCompatibleDC(screen);
        PInvoke.ReleaseDC(HWND.Null, screen);
        using var font = PInvoke.CreateFontIndirect(lf);
        var oldFont = PInvoke.SelectObject(dc, (HGDIOBJ)font.DangerousGetHandle());
        try
        {
            SIZE size;
            fixed (char* p = text) PInvoke.GetTextExtentPoint32W(dc, p, text.Length, &size);
            int w = Math.Max(1, size.cx), h = Math.Max(1, size.cy);

            var bmi = new BITMAPINFO();
            bmi.bmiHeader.biSize = (uint)sizeof(BITMAPINFOHEADER);
            bmi.bmiHeader.biWidth = w;
            bmi.bmiHeader.biHeight = -h; // top-down
            bmi.bmiHeader.biPlanes = 1;
            bmi.bmiHeader.biBitCount = 32;
            bmi.bmiHeader.biCompression = 0; // BI_RGB

            void* bits;
            var bitmap = PInvoke.CreateDIBSection(dc, &bmi, DIB_USAGE.DIB_RGB_COLORS, &bits, HANDLE.Null, 0);
            var oldBitmap = PInvoke.SelectObject(dc, (HGDIOBJ)(nint)bitmap);
            try
            {
                new Span<byte>(bits, w * h * 4).Clear();
                PInvoke.SetBkMode(dc, BACKGROUND_MODE.TRANSPARENT);
                PInvoke.SetTextColor(dc, new COLORREF(0x00FFFFFF));
                fixed (char* p = text) PInvoke.TextOut(dc, 0, 0, p, text.Length);
                PInvoke.GdiFlush();

                var src = new ReadOnlySpan<byte>(bits, w * h * 4);
                var coverage = new byte[w * h];
                for (int i = 0; i < coverage.Length; i++) coverage[i] = src[(i * 4) + 1]; // green channel
                return new TextMask(w, h, coverage);
            }
            finally
            {
                PInvoke.SelectObject(dc, oldBitmap);
                PInvoke.DeleteObject((HGDIOBJ)(nint)bitmap);
            }
        }
        finally
        {
            PInvoke.SelectObject(dc, oldFont);
            PInvoke.DeleteDC(dc);
        }
    }
}
