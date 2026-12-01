namespace PilaBlue.Core.Settings;

/// <summary>Loads and saves <c>settings.json</c>.</summary>
public static class SettingsStore
{
    public const int MaxBytes = 256 * 1024;

    /// <summary>Never throws: missing, unreadable, corrupt or oversized files yield defaults.</summary>
    public static AppSettings Load(string path)
    {
        var loaded = JsonFile.TryRead(path, CoreJsonContext.Default.AppSettings, MaxBytes);
        return SettingsValidator.Normalize(loaded ?? new AppSettings());
    }

    /// <summary>Atomically writes a normalized copy of <paramref name="settings"/>.</summary>
    public static void Save(string path, AppSettings settings)
        => JsonFile.WriteAtomic(path, SettingsValidator.Normalize(settings), CoreJsonContext.Default.AppSettings);
}
