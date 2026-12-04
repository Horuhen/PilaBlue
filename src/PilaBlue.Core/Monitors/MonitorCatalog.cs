using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PilaBlue.Core.Geometry;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace PilaBlue.Core.Monitors;

/// <param name="Id">Stable across reboots: the monitor's device path (falls back to the GDI device name).</param>
/// <param name="GdiName">GDI device name such as <c>\\.\DISPLAY1</c> (changes between sessions).</param>
public sealed record MonitorDescriptor(string Id, string FriendlyName, string GdiName, bool IsPrimary, RectI Bounds, uint Dpi);

/// <summary>Lists the connected monitors.</summary>
public static unsafe class MonitorCatalog
{
    [ThreadStatic]
    private static List<(HMONITOR Handle, string GdiName, bool Primary, RectI Bounds)>? scratch;

    public static IReadOnlyList<MonitorDescriptor> GetMonitors()
    {
        var names = TargetNamesBySource();
        scratch = [];
        try
        {
            PInvoke.EnumDisplayMonitors(HDC.Null, (RECT*)null, &Collect, default);
            return scratch.Select(m =>
            {
                PInvoke.GetDpiForMonitor(m.Handle, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out uint dpi, out _);
                names.TryGetValue(m.GdiName, out var target);
                var id = string.IsNullOrEmpty(target.Path) ? m.GdiName : target.Path;
                var friendly = string.IsNullOrEmpty(target.Friendly) ? m.GdiName.TrimStart('\\', '.') : target.Friendly;
                return new MonitorDescriptor(id, friendly, m.GdiName, m.Primary, m.Bounds, dpi == 0 ? 96 : dpi);
            }).ToList();
        }
        finally
        {
            scratch = null;
        }
    }

    /// <summary>The monitor with <paramref name="id"/>, or the primary one when it is empty or not connected.</summary>
    public static MonitorDescriptor? Find(string id)
    {
        var all = GetMonitors();
        return all.FirstOrDefault(m => !string.IsNullOrEmpty(id) && m.Id == id) ?? all.FirstOrDefault(m => m.IsPrimary) ?? (all.Count > 0 ? all[0] : null);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static BOOL Collect(HMONITOR monitor, HDC hdc, RECT* rect, LPARAM data)
    {
        var info = new MONITORINFOEXW();
        info.monitorInfo.cbSize = (uint)sizeof(MONITORINFOEXW);
        if (PInvoke.GetMonitorInfo(monitor, (MONITORINFO*)&info))
        {
            var r = info.monitorInfo.rcMonitor;
            bool primary = (info.monitorInfo.dwFlags & 1) != 0; // MONITORINFOF_PRIMARY
            scratch!.Add((monitor, info.szDevice.ToString(), primary, new RectI(r.left, r.top, r.right, r.bottom)));
        }

        return true;
    }

    /// <summary>Maps GDI source names (\\.\DISPLAYn) to the attached monitor's device path and friendly name.</summary>
    private static Dictionary<string, (string Path, string Friendly)> TargetNamesBySource()
    {
        var result = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        const QUERY_DISPLAY_CONFIG_FLAGS flags = QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS;
        if (PInvoke.GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount) != WIN32_ERROR.NO_ERROR) return result;

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];
        fixed (DISPLAYCONFIG_PATH_INFO* pp = paths)
        fixed (DISPLAYCONFIG_MODE_INFO* pm = modes)
        {
            if (PInvoke.QueryDisplayConfig(flags, &pathCount, pp, &modeCount, pm, null) != WIN32_ERROR.NO_ERROR) return result;
        }

        for (int i = 0; i < pathCount; i++)
        {
            var path = paths[i];
            var source = new DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            source.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            source.header.size = (uint)sizeof(DISPLAYCONFIG_SOURCE_DEVICE_NAME);
            source.header.adapterId = path.sourceInfo.adapterId;
            source.header.id = path.sourceInfo.id;
            if (PInvoke.DisplayConfigGetDeviceInfo(&source.header) != 0) continue;

            var target = new DISPLAYCONFIG_TARGET_DEVICE_NAME();
            target.header.type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
            target.header.size = (uint)sizeof(DISPLAYCONFIG_TARGET_DEVICE_NAME);
            target.header.adapterId = path.targetInfo.adapterId;
            target.header.id = path.targetInfo.id;
            if (PInvoke.DisplayConfigGetDeviceInfo(&target.header) != 0) continue;

            result[source.viewGdiDeviceName.ToString()] = (target.monitorDevicePath.ToString(), target.monitorFriendlyDeviceName.ToString());
        }

        return result;
    }
}
