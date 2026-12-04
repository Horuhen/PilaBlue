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

    /// <summary>
    /// For live reloads: <c>false</c> when the file exists but cannot be read right now (another process holds it),
    /// so the caller keeps its current settings instead of falling back to defaults.
    /// </summary>
    public static bool TryReload(string path, out AppSettings settings)
    {
        var loaded = JsonFile.TryRead(path, CoreJsonContext.Default.AppSettings, MaxBytes, out bool accessFailed);
        settings = SettingsValidator.Normalize(loaded ?? new AppSettings());
        return !accessFailed;
    }

    /// <summary>Atomically writes a normalized copy of <paramref name="settings"/>.</summary>
    public static void Save(string path, AppSettings settings)
        => JsonFile.WriteAtomic(path, SettingsValidator.Normalize(settings), CoreJsonContext.Default.AppSettings);
}
