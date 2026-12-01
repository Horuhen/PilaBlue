using System.Globalization;

namespace PilaBlue.Core.Geometry;

/// <summary>An integer rectangle in physical screen pixels.</summary>
public readonly record struct RectI(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Formats as <c>left,top,width,height</c> (used on the panel's command line).</summary>
    public string ToArgument() => string.Create(CultureInfo.InvariantCulture, $"{Left},{Top},{Width},{Height}");

    /// <summary>Parses <c>left,top,width,height</c>; returns <c>null</c> for malformed input.</summary>
    public static RectI? ParseArgument(string? text)
    {
        var parts = text?.Split(',');
        if (parts is not { Length: 4 }) return null;
        Span<int> v = stackalloc int[4];
        for (int i = 0; i < 4; i++)
            if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out v[i])) return null;
        if (v[2] <= 0 || v[3] <= 0 || v[2] > 100_000 || v[3] > 100_000) return null;
        return new RectI(v[0], v[1], v[0] + v[2], v[1] + v[3]);
    }
}
