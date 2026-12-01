namespace PilaBlue.Core;

/// <summary>Locations of the files PilaBlue keeps on disk.</summary>
public static class AppPaths
{
    private static readonly Lazy<string> dataDirectory = new(ResolveDataDirectory);

    /// <summary>
    /// The package's local data folder when running with package identity (MSIX);
    /// otherwise <c>%LOCALAPPDATA%\PilaBlue</c>. Created on first access.
    /// </summary>
    public static string DataDirectory => dataDirectory.Value;

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");

    public static string StateFile => Path.Combine(DataDirectory, "state.json");

    private static string ResolveDataDirectory()
    {
        string dir;
        try
        {
            dir = Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PilaBlue");
        }

        Directory.CreateDirectory(dir);
        return dir;
    }
}
