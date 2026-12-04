namespace PilaBlue.Agent.Tests;

public class SafeTextTests
{
    [Fact]
    public void ShortText_IsUnchanged()
        => Assert.Equal("Mouse 😀", SafeText.Clean("Mouse 😀", 64, "…"));

    [Fact]
    public void ControlCharacters_AreRemoved()
        => Assert.Equal("ab", SafeText.Clean("a\r\nb\t", 64, "…"));

    [Fact]
    public void Truncation_NeverSplitsAnEmoji()
    {
        // 62 letters + an emoji (2 UTF-16 units) would end at unit 64: the emoji does not fit with the ellipsis.
        var name = new string('a', 62) + "😀" + "tail";
        var cleaned = SafeText.Clean(name, 64, "…");
        Assert.Equal(new string('a', 62) + "…", cleaned);
        Assert.True(cleaned.Length <= 64);
        Assert.DoesNotContain(cleaned, c => char.IsSurrogate(c));
    }

    [Fact]
    public void Truncated_EndsWithEllipsis_WithinLimit()
    {
        var cleaned = SafeText.Clean(new string('x', 100), 64, "…");
        Assert.Equal(64, cleaned.Length);
        Assert.EndsWith("…", cleaned, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutEllipsis_CutsAtLimit()
        => Assert.Equal(new string('x', 10), SafeText.Clean(new string('x', 20), 10));
}
