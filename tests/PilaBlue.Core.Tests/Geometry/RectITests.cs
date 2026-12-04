using PilaBlue.Core.Geometry;

namespace PilaBlue.Core.Tests.Geometry;

public class RectITests
{
    [Fact]
    public void Argument_RoundTrips()
    {
        var r = new RectI(-1920, 1032, -1800, 1080);
        Assert.Equal("-1920,1032,120,48", r.ToArgument());
        Assert.Equal(r, RectI.ParseArgument(r.ToArgument()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1,2,3")]
    [InlineData("a,b,c,d")]
    [InlineData("0,0,0,10")]
    [InlineData("0,0,-5,10")]
    [InlineData("0,0,999999,10")]
    public void ParseArgument_RejectsMalformed(string? text)
        => Assert.Null(RectI.ParseArgument(text));
}
