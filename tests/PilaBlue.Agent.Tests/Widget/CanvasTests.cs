using PilaBlue.Agent.Widget;

namespace PilaBlue.Agent.Tests.Widget;

public class CanvasTests
{
    private static readonly Rgb Red = new(0xE5, 0x53, 0x4B);

    private static byte Alpha(Canvas c, int x, int y) => c.Pixels[((y * c.Width) + x) * 4 + 3];

    [Fact]
    public void FillRoundedRect_CornersAreCutAndEdgesAreSolid()
    {
        var c = new Canvas(20, 20);
        c.FillRoundedRect(0, 0, 20, 20, 6, Red);
        Assert.Equal(0, Alpha(c, 0, 0));
        Assert.Equal(255, Alpha(c, 10, 0));
        Assert.Equal(255, Alpha(c, 10, 10));
    }

    [Fact]
    public void FillRoundedRect_CornerEdgeIsAntialiased()
    {
        var c = new Canvas(20, 20);
        c.FillRoundedRect(0, 0, 20, 20, 6, Red);
        bool partial = false;
        for (int i = 0; i < 6 && !partial; i++) partial = Alpha(c, i, i) is > 0 and < 255;
        Assert.True(partial, "expected anti-aliased pixels along the rounded corner");
    }

    [Fact]
    public void StrokeRoundedRect_IsHollow()
    {
        var c = new Canvas(30, 20);
        c.StrokeRoundedRect(0, 0, 30, 20, 5, 2, Red);
        Assert.Equal(0, Alpha(c, 0, 0));
        Assert.Equal(255, Alpha(c, 15, 0));
        Assert.Equal(255, Alpha(c, 15, 1));
        Assert.Equal(0, Alpha(c, 15, 10));
    }

    [Fact]
    public void FillRoundedRect_SolidPixelsHaveExactColor()
    {
        var c = new Canvas(20, 20);
        c.FillRoundedRect(0, 0, 20, 20, 4, Red);
        int i = ((10 * 20) + 10) * 4;
        Assert.Equal([Red.B, Red.G, Red.R, (byte)255], c.Pixels[i..(i + 4)]);
    }
}
