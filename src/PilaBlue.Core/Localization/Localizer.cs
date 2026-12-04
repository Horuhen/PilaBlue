using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace PilaBlue.Core.Localization;

/// <summary>Looks up UI strings for one language, falling back to English and then to the key.</summary>
public sealed class Localizer
{
    private static readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> tables = new(StringComparer.Ordinal);

    private readonly IReadOnlyDictionary<string, string> table;
    private readonly IReadOnlyDictionary<string, string> fallback;
    private readonly CultureInfo culture;

    /// <param name="languageSetting"><c>"system"</c> or a supported language code.</param>
    /// <param name="uiCulture">The Windows display language, used when the setting is <c>"system"</c>.</param>
    public Localizer(string languageSetting, CultureInfo uiCulture)
        : this(Resolve(languageSetting, uiCulture), LoadTable(Resolve(languageSetting, uiCulture)))
    {
    }

    internal Localizer(string language, IReadOnlyDictionary<string, string> table)
    {
        Language = language;
        this.table = table;
        fallback = LoadTable(Languages.Fallback);
        culture = CultureInfo.GetCultureInfo(language);
    }

    /// <summary>The resolved language code, e.g. <c>es-419</c>.</summary>
    public string Language { get; }

    public string this[string key]
        => table.TryGetValue(key, out var v) ? v
         : fallback.TryGetValue(key, out var f) ? f
         : key;

    public string Format(string key, params object[] args)
        => string.Format(culture, this[key], args);

    /// <summary>Maps a language setting to a supported language code.</summary>
    public static string Resolve(string setting, CultureInfo ui)
    {
        ArgumentNullException.ThrowIfNull(ui);
        if (Languages.Supported.Contains(setting)) return setting;
        return ui.TwoLetterISOLanguageName switch
        {
            "es" => "es-419",
            "pt" => "pt-BR",
            "fr" => "fr-FR",
            "de" => "de-DE",
            _ => Languages.Fallback,
        };
    }

    /// <summary>Loads (and caches) the embedded string table for a supported language.</summary>
    internal static IReadOnlyDictionary<string, string> LoadTable(string language)
        => tables.GetOrAdd(language, static lang =>
        {
            using var stream = typeof(Localizer).Assembly.GetManifestResourceStream($"PilaBlue.Strings.{lang}.json");
            if (stream is null) return new Dictionary<string, string>(StringComparer.Ordinal);
            return JsonSerializer.Deserialize(stream, CoreJsonContext.Default.DictionaryStringString)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        });
}
