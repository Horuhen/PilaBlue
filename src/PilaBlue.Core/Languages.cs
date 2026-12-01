namespace PilaBlue.Core;

/// <summary>Languages PilaBlue ships translations for.</summary>
public static class Languages
{
    public const string System = "system";
    public const string Fallback = "en-US";

    public static IReadOnlyList<string> Supported { get; } = ["en-US", "es-419", "pt-BR", "fr-FR", "de-DE"];
}
