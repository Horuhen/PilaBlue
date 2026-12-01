using Microsoft.Win32;

namespace PilaBlue.Agent.Theme;

/// <summary>Reads whether the taskbar uses the light theme.</summary>
internal static class TaskbarTheme
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsLight()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue("SystemUsesLightTheme") is int v && v != 0;
    }
}
