using System.ComponentModel;
using System.Diagnostics;
using PilaBlue.Core.Geometry;

namespace PilaBlue.Agent;

/// <summary>Starts the panel (PilaBlue.Settings), optionally anchored to the widget.</summary>
internal static class SettingsLauncher
{
    public static string PanelPath => Path.Combine(AppContext.BaseDirectory, "Settings", "PilaBlue.Settings.exe");

    public static void Open(RectI? anchor)
    {
        var path = PanelPath;
        if (!File.Exists(path))
        {
            Log.Info("Panel", $"not found: {path}");
            return;
        }

        var psi = new ProcessStartInfo(path) { UseShellExecute = false };
        if (anchor is { } a)
        {
            psi.ArgumentList.Add("--anchor");
            psi.ArgumentList.Add(a.ToArgument());
        }

        try
        {
            using var _ = Process.Start(psi);
        }
        catch (Win32Exception ex)
        {
            Log.Error("Panel", ex);
        }
    }
}
