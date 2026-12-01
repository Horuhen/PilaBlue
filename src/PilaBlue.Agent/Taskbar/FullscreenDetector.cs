using System.Diagnostics;
using PilaBlue.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace PilaBlue.Agent.Taskbar;

/// <summary>Detects an app covering a whole monitor (video, game, presentation).</summary>
internal static unsafe class FullscreenDetector
{
    // Shell surfaces that may cover the screen but are not "fullscreen apps" (validated in the spike).
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow",
        "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow",
    };

    private static readonly HashSet<string> ShellProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartMenuExperienceHost", "SearchHost", "ShellExperienceHost", "ShellHost",
    };

    public static bool IsFullscreenOn(HWND foreground, RectI monitor)
    {
        if (foreground.IsNull || foreground == PInvoke.GetShellWindow() || foreground == PInvoke.GetDesktopWindow()) return false;
        if (!PInvoke.GetWindowRect(foreground, out var r)) return false;
        if (r.left > monitor.Left || r.top > monitor.Top || r.right < monitor.Right || r.bottom < monitor.Bottom) return false;
        if (ShellClasses.Contains(ClassOf(foreground))) return false;
        return !ShellProcesses.Contains(ProcessOf(foreground));
    }

    private static string ClassOf(HWND h)
    {
        char* p = stackalloc char[128];
        int n = PInvoke.GetClassName(h, p, 128);
        return new string(p, 0, n);
    }

    private static string ProcessOf(HWND h)
    {
        uint pid;
        PInvoke.GetWindowThreadProcessId(h, &pid);
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch (ArgumentException)
        {
            return "";
        }
        catch (InvalidOperationException)
        {
            return "";
        }
    }
}
