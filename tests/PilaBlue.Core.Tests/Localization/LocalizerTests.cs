using System.Globalization;
using System.Text.RegularExpressions;
using PilaBlue.Core.Localization;

namespace PilaBlue.Core.Tests.Localization;

public partial class LocalizerTests
{
    [Theory]
    [InlineData("es-MX", "es-419")]
    [InlineData("es-ES", "es-419")]
    [InlineData("es-CO", "es-419")]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("fr-CA", "fr-FR")]
    [InlineData("de-AT", "de-DE")]
    [InlineData("en-GB", "en-US")]
    [InlineData("ja-JP", "en-US")]
    public void Resolve_System_MapsCulture(string ui, string expected)
        => Assert.Equal(expected, Localizer.Resolve("system", new CultureInfo(ui)));

    [Fact]
    public void Resolve_ExplicitLanguage_Wins()
        => Assert.Equal("de-DE", Localizer.Resolve("de-DE", new CultureInfo("es-MX")));

    [Fact]
    public void Resolve_UnknownSetting_FollowsSystem()
        => Assert.Equal("pt-BR", Localizer.Resolve("xx-YY", new CultureInfo("pt-BR")));

    [Fact]
    public void AllLanguages_HaveSameKeysAsEnglish()
    {
        var english = Localizer.LoadTable("en-US").Keys.Order().ToArray();
        Assert.NotEmpty(english);
        foreach (var lang in Languages.Supported)
            Assert.Equal(english, Localizer.LoadTable(lang).Keys.Order().ToArray());
    }

    [Fact]
    public void AllLanguages_HaveNoEmptyValues()
    {
        foreach (var lang in Languages.Supported)
            foreach (var (key, value) in Localizer.LoadTable(lang))
                Assert.False(string.IsNullOrWhiteSpace(value), $"{lang}:{key} is empty");
    }

    [Fact]
    public void AllLanguages_FormatPlaceholdersMatchEnglish()
    {
        var english = Localizer.LoadTable("en-US");
        foreach (var lang in Languages.Supported)
        {
            var table = Localizer.LoadTable(lang);
            foreach (var (key, value) in english)
                Assert.True(Placeholders(value).SetEquals(Placeholders(table[key])), $"{lang}:{key} placeholders differ");
        }
    }

    [Fact]
    public void Indexer_ReturnsTranslation()
    {
        var es = new Localizer("es-419", CultureInfo.InvariantCulture);
        Assert.Equal("es-419", es.Language);
        Assert.Equal("Salir", es["Menu.Exit"]);
    }

    [Fact]
    public void Format_FillsPlaceholders()
    {
        var en = new Localizer("en-US", CultureInfo.InvariantCulture);
        Assert.Equal("Mouse battery is at 15%", en.Format("Toast.LowBattery", "Mouse", 15));
    }

    [Fact]
    public void MissingKey_FallsBackToEnglishThenKey()
    {
        // A table missing a key (e.g. a partially translated language) falls back to English.
        var partial = new Localizer("de-DE", new Dictionary<string, string>());
        Assert.Equal("Exit", partial["Menu.Exit"]);
        Assert.Equal("No.Such.Key", partial["No.Such.Key"]);
    }

    private static HashSet<string> Placeholders(string s)
        => PlaceholderPattern().Matches(s).Select(m => m.Value).ToHashSet();

    [GeneratedRegex(@"\{\d+\}")]
    private static partial Regex PlaceholderPattern();
}
