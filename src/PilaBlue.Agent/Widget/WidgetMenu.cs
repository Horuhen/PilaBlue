using PilaBlue.Core.Localization;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace PilaBlue.Agent.Widget;

internal enum WidgetMenuCommand
{
    None = 0,
    Settings = 1,
    ToggleMute = 2,
    Exit = 3,
}

/// <summary>The widget's right-click menu.</summary>
internal static unsafe class WidgetMenu
{
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_RIGHTALIGN = 0x0008;
    private const uint TPM_BOTTOMALIGN = 0x0020;
    private const uint TPM_RETURNCMD = 0x0100;

    public static WidgetMenuCommand Show(HWND owner, int x, int y, Localizer strings, bool muted)
    {
        ArgumentNullException.ThrowIfNull(strings);
        var menu = PInvoke.CreatePopupMenu();
        try
        {
            Append(menu, MENU_ITEM_FLAGS.MF_STRING, WidgetMenuCommand.Settings, strings["Menu.Settings"]);
            Append(menu, MENU_ITEM_FLAGS.MF_STRING | (muted ? MENU_ITEM_FLAGS.MF_CHECKED : 0), WidgetMenuCommand.ToggleMute, strings["Menu.MuteAll"]);
            PInvoke.AppendMenu(menu, MENU_ITEM_FLAGS.MF_SEPARATOR, 0, default(PCWSTR));
            Append(menu, MENU_ITEM_FLAGS.MF_STRING, WidgetMenuCommand.Exit, strings["Menu.Exit"]);

            // Required so the menu closes when the user clicks elsewhere.
            PInvoke.SetForegroundWindow(owner);
            var cmd = PInvoke.TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN | TPM_RIGHTALIGN, x, y, owner, null);
            PInvoke.PostMessage(owner, PInvoke.WM_NULL, default, default);
            return (WidgetMenuCommand)cmd.Value;
        }
        finally
        {
            PInvoke.DestroyMenu(menu);
        }
    }

    private static void Append(HMENU menu, MENU_ITEM_FLAGS flags, WidgetMenuCommand id, string text)
    {
        fixed (char* p = text) PInvoke.AppendMenu(menu, flags, (nuint)id, p);
    }
}
