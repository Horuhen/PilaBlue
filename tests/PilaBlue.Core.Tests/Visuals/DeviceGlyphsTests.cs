using PilaBlue.Core.Devices;
using PilaBlue.Core.Localization;
using PilaBlue.Core.Visuals;

namespace PilaBlue.Core.Tests.Visuals;

public class DeviceGlyphsTests
{
    [Fact]
    public void EveryKind_HasItsOwnGlyph()
    {
        var glyphs = Enum.GetValues<DeviceKind>().Select(DeviceGlyphs.For).ToArray();
        Assert.All(glyphs, g => Assert.False(string.IsNullOrEmpty(g)));
        Assert.Equal(glyphs.Length, glyphs.Distinct().Count());
    }

    [Fact]
    public void EveryKind_HasAName()
    {
        var english = Localizer.LoadTable("en-US");
        foreach (var kind in Enum.GetValues<DeviceKind>())
            Assert.True(english.ContainsKey(DeviceGlyphs.NameKey(kind)), $"missing {DeviceGlyphs.NameKey(kind)}");
    }
}
