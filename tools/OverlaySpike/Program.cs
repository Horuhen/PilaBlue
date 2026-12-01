// OverlaySpike (widget mode): a single always-on-top box over the PRIMARY
// taskbar that keeps itself next to the notification area and moves out of
// the way of the app buttons, measured with UI Automation.
//   OverlaySpike.exe [--width <px at 96 dpi>] [--left]
// Prints diagnostics; close the console to quit.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

unsafe
{
    int wi = Array.IndexOf(args, "--width");
    if (wi >= 0 && wi + 1 < args.Length) Spike.Width96 = int.Parse(args[wi + 1]);
    Spike.PreferLeft = args.Contains("--left");

    // .NET already initialized this thread as MTA, which is what UI Automation clients should use.
    Spike.InitUia();

    var hInst = (HINSTANCE)PInvoke.GetModuleHandle((string?)null).DangerousGetHandle();
    fixed (char* cls = "PilaBlueOverlaySpike")
    fixed (char* msgCls = "PilaBlueOverlaySpike.Msg")
    {
        var wc = new WNDCLASSEXW { cbSize = (uint)sizeof(WNDCLASSEXW), lpfnWndProc = &Spike.WndProc, hInstance = hInst, lpszClassName = cls };
        PInvoke.RegisterClassEx(wc);
        var wc2 = new WNDCLASSEXW { cbSize = (uint)sizeof(WNDCLASSEXW), lpfnWndProc = &Spike.MsgProc, hInstance = hInst, lpszClassName = msgCls };
        PInvoke.RegisterClassEx(wc2);
    }

    Spike.TaskbarCreated = PInvoke.RegisterWindowMessage("TaskbarCreated");
    // Hidden, normal top-level window: receives broadcasts such as TaskbarCreated.
    Spike.MsgWnd = PInvoke.CreateWindowEx(0, "PilaBlueOverlaySpike.Msg", "PilaBlue spike msg", WINDOW_STYLE.WS_OVERLAPPED, 0, 0, 0, 0, HWND.Null, null, null, null);
    Spike.Overlay = PInvoke.CreateWindowEx(
        WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_NOACTIVATE,
        "PilaBlueOverlaySpike", "PilaBlue overlay spike", WINDOW_STYLE.WS_POPUP, 0, 0, 10, 10, HWND.Null, null, null, null);
    Spike.Reposition("start");

    foreach (var (a, b) in new[] {
        (PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND),
        (PInvoke.EVENT_OBJECT_CREATE, PInvoke.EVENT_OBJECT_HIDE),          // CREATE, DESTROY, SHOW, HIDE
        (PInvoke.EVENT_OBJECT_REORDER, PInvoke.EVENT_OBJECT_REORDER),
        (PInvoke.EVENT_OBJECT_LOCATIONCHANGE, PInvoke.EVENT_OBJECT_LOCATIONCHANGE) })
        Spike.Hooks.Add(PInvoke.SetWinEventHook(a, b, null, &Spike.OnWinEvent, 0, 0, PInvoke.WINEVENT_OUTOFCONTEXT));

    while (PInvoke.GetMessage(out var msg, HWND.Null, 0, 0) > 0)
    {
        PInvoke.TranslateMessage(msg);
        PInvoke.DispatchMessage(msg);
    }
}

static unsafe class Spike
{
    public static int Width96 = 120;
    public static bool PreferLeft;
    public static uint TaskbarCreated;
    public static HWND MsgWnd, Overlay;
    public static readonly List<object> Hooks = new();
    static IUIAutomation? uia;
    static bool hidden, fullscreenHidden;
    static HWND lastTaskbar, lastTray;
    const nuint RepositionTimer = 1, ZOrderTimer = 2;
    static int zorderTicks;

    public static void InitUia()
    {
        // AOT-safe activation: raw CoCreateInstance + source-generated ComWrappers.
        Marshal.ThrowExceptionForHR(Native.CoCreateInstance(typeof(CUIAutomation8).GUID, 0, 1 /*CLSCTX_INPROC_SERVER*/, typeof(IUIAutomation).GUID, out nint ppv));
        try { uia = (IUIAutomation)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(ppv, CreateObjectFlags.None); }
        finally { Marshal.Release(ppv); }
    }

    public static void ScheduleReposition() => PInvoke.SetTimer(MsgWnd, RepositionTimer, 250, null);

    record struct Measure(RECT Bar, RECT Tray, RECT Apps, int Buttons, double Ms);

    static Measure? MeasureTaskbar()
    {
        var bar = PInvoke.FindWindowEx(HWND.Null, HWND.Null, "Shell_TrayWnd", null);
        if (bar.IsNull) return null;
        var tray = PInvoke.FindWindowEx(bar, HWND.Null, "TrayNotifyWnd", null);
        lastTaskbar = bar; lastTray = tray;
        PInvoke.GetWindowRect(bar, out var barRect);
        PInvoke.GetWindowRect(tray, out var trayRect);

        var sw = Stopwatch.StartNew();
        var root = uia!.ElementFromHandle(bar);
        var all = uia.CreateTrueCondition();
        var arr = root.FindAll(TreeScope.TreeScope_Descendants, all);
        int n = arr.get_Length();
        RECT apps = new() { left = int.MaxValue, right = int.MinValue, top = barRect.top, bottom = barRect.bottom };
        int buttons = 0;
        for (int i = 0; i < n; i++)
        {
            var e = arr.GetElement(i);
            var ct = e.get_CurrentControlType();
            if (ct != UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId) continue;
            BSTR cls = e.get_CurrentClassName();
            string c = cls.ToString() ?? "";
            System.Runtime.InteropServices.Marshal.FreeBSTR((nint)cls.Value);
            if (c.StartsWith("SystemTray.", StringComparison.Ordinal)) continue;
            RECT r = e.get_CurrentBoundingRectangle();
            if (r.right <= r.left) continue;
            apps.left = Math.Min(apps.left, r.left);
            apps.right = Math.Max(apps.right, r.right);
            buttons++;
        }
        return new Measure(barRect, trayRect, apps, buttons, sw.Elapsed.TotalMilliseconds);
    }

    public static void Reposition(string why)
    {
        var m = MeasureTaskbar();
        if (m is null) { Console.WriteLine($"[{T}] ({why}) no taskbar"); return; }
        var v = m.Value;
        var mon = PInvoke.MonitorFromWindow(lastTaskbar, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        PInvoke.GetDpiForMonitor(mon, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _);
        int S(int x) => x * (int)dpi / 96;
        int w = S(Width96), margin = S(8);
        int h = v.Bar.bottom - v.Bar.top;

        int rightGapL = v.Apps.right + margin, rightGapR = v.Tray.left;
        int leftGapL = v.Bar.left + margin, leftGapR = v.Apps.left - margin;
        bool fitsRight = rightGapR - rightGapL >= w, fitsLeft = leftGapR - leftGapL >= w;
        string side; int x;
        if (!PreferLeft && fitsRight) { side = "right"; x = rightGapR - w; }
        else if (PreferLeft && fitsLeft) { side = "left"; x = leftGapL; }
        else if (fitsRight) { side = "right(fallback)"; x = rightGapR - w; }
        else if (fitsLeft) { side = "left(fallback)"; x = leftGapL; }
        else { side = "HIDDEN (no fit)"; x = 0; }

        Console.WriteLine($"[{T}] ({why}) uia {v.Ms:F1} ms, {v.Buttons} buttons, apps={v.Apps.left}..{v.Apps.right}, tray.left={v.Tray.left}, dpi={dpi} -> {side} x={x} w={w}");
        hidden = side.StartsWith("HIDDEN", StringComparison.Ordinal);
        if (hidden || fullscreenHidden) { PInvoke.ShowWindow(Overlay, SHOW_WINDOW_CMD.SW_HIDE); return; }
        PInvoke.SetWindowPos(Overlay, new HWND((nint)(-1)), x, v.Bar.top, w, h, SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
        PInvoke.InvalidateRect(Overlay, (RECT*)null, true);
    }

    static string T => DateTime.Now.ToString("HH:mm:ss.fff");

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    public static void OnWinEvent(HWINEVENTHOOK hook, uint ev, HWND hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (hwnd == Overlay || hwnd == MsgWnd) return;
        if (ev == PInvoke.EVENT_OBJECT_LOCATIONCHANGE)
        {
            if (idObject == 0 && (hwnd == lastTray || hwnd == lastTaskbar)) ScheduleReposition();
            return;
        }
        if (ev is PInvoke.EVENT_OBJECT_CREATE or PInvoke.EVENT_OBJECT_DESTROY or PInvoke.EVENT_OBJECT_SHOW or PInvoke.EVENT_OBJECT_HIDE)
        {
            // Only top-level windows change the taskbar's button list.
            if (idObject != 0 || hwnd.IsNull || PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_PARENT) != PInvoke.GetDesktopWindow()) return;
            if (ev == PInvoke.EVENT_OBJECT_CREATE && ClassOf(hwnd) == "Shell_TrayWnd") Console.WriteLine($"[{T}] taskbar re-created (winevent)");
            ScheduleReposition();
            return;
        }
        // Foreground / reorder: fullscreen check + keep on top.
        bool full = IsFullscreen(PInvoke.GetForegroundWindow());
        if (full != fullscreenHidden)
        {
            fullscreenHidden = full;
            Console.WriteLine($"[{T}] fullscreen={full} (fg class={ClassOf(PInvoke.GetForegroundWindow())}, proc={ProcOf(PInvoke.GetForegroundWindow())})");
            PInvoke.ShowWindow(Overlay, full || hidden ? SHOW_WINDOW_CMD.SW_HIDE : SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE);
        }
        if (!full && !hidden)
        {
            BringToTop();
            // Shell surfaces (Start, Search) lift the taskbar into a higher band while open;
            // re-assert a few times after the transition settles.
            zorderTicks = 4;
            PInvoke.SetTimer(MsgWnd, ZOrderTimer, 150, null);
        }
    }

    static void BringToTop()
    {
        PInvoke.SetWindowPos(Overlay, new HWND((nint)(-1)), 0, 0, 0, 0,
            SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);
    }

    static readonly string[] ShellClasses = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow"];
    static readonly string[] ShellProcs = ["StartMenuExperienceHost", "SearchHost", "ShellExperienceHost", "ShellHost"];

    static bool IsFullscreen(HWND fg)
    {
        if (fg.IsNull || fg == PInvoke.GetShellWindow() || fg == PInvoke.GetDesktopWindow()) return false;
        if (ShellClasses.Contains(ClassOf(fg))) return false;
        if (ShellProcs.Contains(ProcOf(fg), StringComparer.OrdinalIgnoreCase)) return false;
        var monFg = PInvoke.MonitorFromWindow(fg, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL);
        var monBar = PInvoke.MonitorFromWindow(lastTaskbar, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        if (monFg != monBar) return false;
        PInvoke.GetWindowRect(fg, out var r);
        var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        PInvoke.GetMonitorInfo(monBar, ref mi);
        return r.left <= mi.rcMonitor.left && r.top <= mi.rcMonitor.top && r.right >= mi.rcMonitor.right && r.bottom >= mi.rcMonitor.bottom;
    }

    static string ClassOf(HWND h)
    {
        char* p = stackalloc char[128];
        int n = PInvoke.GetClassName(h, p, 128);
        return new string(p, 0, n);
    }

    static string ProcOf(HWND h)
    {
        uint pid;
        PInvoke.GetWindowThreadProcessId(h, &pid);
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName; } catch { return "?"; }
    }


    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    public static LRESULT MsgProc(HWND hwnd, uint msg, WPARAM wp, LPARAM lp)
    {
        if (msg == PInvoke.WM_TIMER && wp.Value == RepositionTimer)
        {
            PInvoke.KillTimer(hwnd, RepositionTimer);
            Reposition("event");
            return new LRESULT(0);
        }
        if (msg == PInvoke.WM_TIMER && wp.Value == ZOrderTimer)
        {
            if (--zorderTicks <= 0) PInvoke.KillTimer(hwnd, ZOrderTimer);
            if (!hidden && !fullscreenHidden) BringToTop();
            return new LRESULT(0);
        }
        if (TaskbarCreated != 0 && msg == TaskbarCreated)
        {
            Console.WriteLine($"[{T}] TaskbarCreated received");
            ScheduleReposition();
            return new LRESULT(0);
        }
        if (msg == PInvoke.WM_DISPLAYCHANGE) { ScheduleReposition(); return new LRESULT(0); }
        return PInvoke.DefWindowProc(hwnd, msg, wp, lp);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(System.Runtime.CompilerServices.CallConvStdcall)])]
    public static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wp, LPARAM lp)
    {
        if (msg == PInvoke.WM_PAINT)
        {
            var hdc = PInvoke.BeginPaint(hwnd, out var ps);
            PInvoke.GetClientRect(hwnd, out var rc);
            var brush = PInvoke.CreateSolidBrush(new COLORREF(0x00302820));
            PInvoke.FillRect(hdc, &rc, brush);
            PInvoke.DeleteObject(brush);
            PInvoke.SetBkMode(hdc, BACKGROUND_MODE.TRANSPARENT);
            PInvoke.SetTextColor(hdc, new COLORREF(0x0043A02E));
            uint dpi = PInvoke.GetDpiForWindow(hwnd);
            var lf = new LOGFONTW { lfHeight = -(int)(14 * dpi / 96), lfWeight = 700 };
            lf.lfFaceName = "Segoe UI Variable Small";
            using var font = PInvoke.CreateFontIndirect(lf);
            var old = PInvoke.SelectObject(hdc, (HGDIOBJ)font.DangerousGetHandle());
            fixed (char* t = "PilaBlue 87%")
                PInvoke.DrawText(hdc, t, 12, &rc, DRAW_TEXT_FORMAT.DT_CENTER | DRAW_TEXT_FORMAT.DT_VCENTER | DRAW_TEXT_FORMAT.DT_SINGLELINE);
            PInvoke.SelectObject(hdc, old);
            PInvoke.EndPaint(hwnd, ps);
            return new LRESULT(0);
        }
        if (msg == PInvoke.WM_DPICHANGED) { ScheduleReposition(); return new LRESULT(0); }
        return PInvoke.DefWindowProc(hwnd, msg, wp, lp);
    }
}

static partial class Native
{
    [LibraryImport("ole32.dll")]
    public static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint ppv);
}
