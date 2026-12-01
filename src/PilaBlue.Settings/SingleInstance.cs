using System.Runtime.InteropServices;

namespace PilaBlue.Settings;

/// <summary>Brings an already open panel to the front.</summary>
internal static partial class SingleInstance
{
    public const string WindowTitle = "PilaBlue";

    public static void ActivateExisting()
    {
        var hwnd = FindWindowW("WinUIDesktopWin32WindowClass", WindowTitle);
        if (hwnd == 0) return;
        ShowWindow(hwnd, 9); // SW_RESTORE
        SetForegroundWindow(hwnd);
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowW(string className, string windowName);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint hwnd, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint hwnd);
}
