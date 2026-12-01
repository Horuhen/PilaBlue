using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using PilaBlue.Core.Geometry;
using PilaBlue.Core.Monitors;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace PilaBlue.Agent.Taskbar;

/// <summary>
/// Measures the taskbar of the chosen monitor with UI Automation and re-measures when
/// windows appear/disappear or the taskbar moves (no polling). See docs/notes/overlay-spike.md.
/// </summary>
internal sealed unsafe partial class TaskbarObserver : IDisposable
{
    private const nuint MeasureTimer = 20;
    private const nuint RetryTimer = 21;
    private const uint DebounceMs = 250;
    private const uint RetryMs = 1000;
    private const int MaxRetries = 15;

    private static TaskbarObserver? instance;

    private readonly MessageWindow messages;
    private readonly IUIAutomation uia;
    private readonly List<UnhookWinEventSafeHandle> hooks = [];
    private string monitorId;
    private HWND bar;
    private HWND trayWindow;
    private int retries;

    public TaskbarObserver(MessageWindow messages, string monitorId)
    {
        if (instance is not null) throw new InvalidOperationException("Only one TaskbarObserver per process.");
        instance = this;
        this.messages = messages;
        this.monitorId = monitorId;
        uia = CreateAutomation();

        Hook(PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND);
        Hook(PInvoke.EVENT_OBJECT_CREATE, PInvoke.EVENT_OBJECT_HIDE); // CREATE, DESTROY, SHOW, HIDE
        Hook(PInvoke.EVENT_OBJECT_REORDER, PInvoke.EVENT_OBJECT_REORDER);
        Hook(PInvoke.EVENT_OBJECT_LOCATIONCHANGE, PInvoke.EVENT_OBJECT_LOCATIONCHANGE);

        Measure();
    }

    public TaskbarGeometry? Current { get; private set; }

    /// <summary>The measured geometry changed (or the taskbar disappeared).</summary>
    public event Action? Changed;

    /// <summary>A window came to the foreground, or the z-order changed.</summary>
    public event Action<HWND>? ForegroundChanged;

    public void SetMonitor(string id)
    {
        if (id == monitorId) return;
        monitorId = id;
        Measure();
    }

    /// <summary>Re-measures after a short quiet period.</summary>
    public void Refresh() => messages.Debounce(MeasureTimer, DebounceMs, Measure);

    private void Measure()
    {
        TaskbarGeometry? g = null;
        try
        {
            g = MeasureCore();
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            Log.Info("Taskbar", $"measure failed: {ex.GetType().Name} 0x{ex.HResult:X8}");
        }

        // While Explorer (re)builds the taskbar the measurement can be incomplete; try again shortly.
        if (g is null || g.Tray.IsEmpty)
        {
            if (retries++ < MaxRetries) messages.Debounce(RetryTimer, RetryMs, Measure);
        }
        else
        {
            retries = 0;
        }

        if (g != Current)
        {
            Current = g;
            Changed?.Invoke();
        }
    }

    private TaskbarGeometry? MeasureCore()
    {
        var monitor = MonitorCatalog.Find(monitorId);
        if (monitor is null) return null;
        (bar, trayWindow) = FindTaskbar(monitor.Bounds);
        if (bar.IsNull) return null;

        PInvoke.GetWindowRect(bar, out var br);
        var barRect = new RectI(br.left, br.top, br.right, br.bottom);
        RectI? trayRect = null;
        if (!trayWindow.IsNull && PInvoke.GetWindowRect(trayWindow, out var tr)) trayRect = new RectI(tr.left, tr.top, tr.right, tr.bottom);

        var hmon = PInvoke.MonitorFromWindow(bar, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        PInvoke.GetDpiForMonitor(hmon, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _);

        return TaskbarGeometryBuilder.Build(monitor.Id, barRect, monitor.Bounds, trayRect, Buttons(bar), dpi == 0 ? 96 : dpi, IsAutoHideEnabled());
    }

    /// <summary>The taskbar window covering the monitor (falls back to the primary taskbar).</summary>
    private static (HWND Bar, HWND Tray) FindTaskbar(RectI monitor)
    {
        var primary = PInvoke.FindWindowEx(HWND.Null, HWND.Null, "Shell_TrayWnd", null);
        if (OnMonitor(primary, monitor)) return (primary, PInvoke.FindWindowEx(primary, HWND.Null, "TrayNotifyWnd", null));

        HWND h = HWND.Null;
        while (!(h = PInvoke.FindWindowEx(HWND.Null, h, "Shell_SecondaryTrayWnd", null)).IsNull)
            if (OnMonitor(h, monitor)) return (h, HWND.Null);

        // Chosen monitor has no taskbar: use the primary one.
        return primary.IsNull ? default : (primary, PInvoke.FindWindowEx(primary, HWND.Null, "TrayNotifyWnd", null));
    }

    private static bool OnMonitor(HWND window, RectI monitor)
    {
        if (window.IsNull || !PInvoke.GetWindowRect(window, out var r)) return false;
        int cx = (r.left + r.right) / 2, cy = (r.top + r.bottom) / 2;
        return cx >= monitor.Left && cx < monitor.Right && cy >= monitor.Top - 8 && cy < monitor.Bottom + 8;
    }

    private List<TaskbarButton> Buttons(HWND taskbar)
    {
        var result = new List<TaskbarButton>();
        var root = uia.ElementFromHandle(taskbar);
        var all = uia.CreateTrueCondition();
        var array = root.FindAll(TreeScope.TreeScope_Descendants, all);
        int n = array.get_Length();
        for (int i = 0; i < n; i++)
        {
            var e = array.GetElement(i);
            if (e.get_CurrentControlType() != UIA_CONTROLTYPE_ID.UIA_ButtonControlTypeId) continue;
            var cls = e.get_CurrentClassName();
            string name = cls.ToString() ?? "";
            Marshal.FreeBSTR((nint)cls.Value);
            var r = e.get_CurrentBoundingRectangle();
            result.Add(new TaskbarButton(new RectI(r.left, r.top, r.right, r.bottom), name.StartsWith("SystemTray.", StringComparison.Ordinal)));
        }

        return result;
    }

    private static bool IsAutoHideEnabled()
    {
        var data = new AppBarData { cbSize = (uint)sizeof(AppBarData) };
        return (SHAppBarMessage(4 /* ABM_GETSTATE */, ref data) & 1) != 0; // ABS_AUTOHIDE
    }

    /// <summary>APPBARDATA (64-bit layout; PilaBlue ships x64 and ARM64 only).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public uint cbSize;
        public nint hWnd;
        public uint uCallbackMessage;
        public uint uEdge;
        public RECT rc;
        public nint lParam;
    }

    [LibraryImport("shell32.dll")]
    private static partial nuint SHAppBarMessage(uint message, ref AppBarData data);

    private static IUIAutomation CreateAutomation()
    {
        // AOT-safe activation: raw CoCreateInstance + source-generated ComWrappers.
        Marshal.ThrowExceptionForHR(CoCreateInstance(typeof(CUIAutomation8).GUID, 0, 1 /* CLSCTX_INPROC_SERVER */, typeof(IUIAutomation).GUID, out nint ppv));
        try
        {
            return (IUIAutomation)new StrategyBasedComWrappers().GetOrCreateObjectForComInstance(ppv, CreateObjectFlags.None);
        }
        finally
        {
            Marshal.Release(ppv);
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid clsid, nint outer, uint context, in Guid iid, out nint ppv);

    private void Hook(uint min, uint max)
        => hooks.Add(PInvoke.SetWinEventHook(min, max, null, &OnWinEvent, 0, 0, PInvoke.WINEVENT_OUTOFCONTEXT));

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static void OnWinEvent(HWINEVENTHOOK hook, uint ev, HWND hwnd, int idObject, int idChild, uint thread, uint time)
    {
        var self = instance;
        if (self is null) return;
        try
        {
            self.OnEvent(ev, hwnd, idObject);
        }
        catch (Exception ex)
        {
            Log.Error("Taskbar.Event", ex);
        }
    }

    private void OnEvent(uint ev, HWND hwnd, int idObject)
    {
        switch (ev)
        {
            case PInvoke.EVENT_OBJECT_LOCATIONCHANGE:
                if (idObject == 0 && !hwnd.IsNull && (hwnd == bar || hwnd == trayWindow)) Refresh();
                return;

            case PInvoke.EVENT_OBJECT_CREATE or PInvoke.EVENT_OBJECT_DESTROY or PInvoke.EVENT_OBJECT_SHOW or PInvoke.EVENT_OBJECT_HIDE:
                // Only top-level windows change the taskbar's buttons (this also catches a re-created taskbar).
                if (idObject != 0 || hwnd.IsNull || PInvoke.GetAncestor(hwnd, GET_ANCESTOR_FLAGS.GA_PARENT) != PInvoke.GetDesktopWindow()) return;
                Refresh();
                return;

            default: // EVENT_SYSTEM_FOREGROUND, EVENT_OBJECT_REORDER
                ForegroundChanged?.Invoke(PInvoke.GetForegroundWindow());
                return;
        }
    }

    public void Dispose()
    {
        foreach (var h in hooks) h.Dispose();
        hooks.Clear();
        instance = null;
    }
}
