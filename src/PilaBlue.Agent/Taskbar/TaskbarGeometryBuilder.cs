using PilaBlue.Core.Geometry;

namespace PilaBlue.Agent.Taskbar;

/// <summary>A button found on the taskbar by UI Automation.</summary>
/// <param name="IsTray">Part of the notification area / clock (class name <c>SystemTray.*</c>).</param>
internal readonly record struct TaskbarButton(RectI Bounds, bool IsTray);

/// <summary>Turns raw taskbar measurements into a <see cref="TaskbarGeometry"/>.</summary>
internal static class TaskbarGeometryBuilder
{
    /// <summary>Buttons further apart than this (logical px) belong to different groups.</summary>
    private const int GroupGap = 48;

    public static TaskbarGeometry Build(string monitorId, RectI bar, RectI monitor, RectI? trayWindow, IReadOnlyList<TaskbarButton> buttons, uint dpi, bool autoHideEnabled)
    {
        ArgumentNullException.ThrowIfNull(buttons);
        var valid = buttons.Where(b => !b.Bounds.IsEmpty).ToList();

        RectI tray = trayWindow is { IsEmpty: false } t ? t
            : valid.Where(b => b.IsTray).Select(b => b.Bounds).Aggregate((RectI?)null, Union)
            ?? new RectI(bar.Right - 1, bar.Top, bar.Right, bar.Bottom);

        // Group app buttons left to right; the biggest group is the main cluster
        // (Start, Search, Task View, apps). Groups to its left are reserved (e.g. Widgets).
        var apps = valid.Where(b => !b.IsTray).Select(b => b.Bounds).OrderBy(r => r.Left).ToList();
        int gap = (int)Math.Round(GroupGap * dpi / 96.0);
        var groups = new List<RectI>();
        var sizes = new List<int>();
        foreach (var r in apps)
        {
            if (groups.Count > 0 && r.Left - groups[^1].Right <= gap)
            {
                groups[^1] = Union(groups[^1], r);
                sizes[^1]++;
            }
            else
            {
                groups.Add(r);
                sizes.Add(1);
            }
        }

        RectI appsRect = default;
        RectI? reserved = null;
        if (groups.Count > 0)
        {
            int main = sizes.IndexOf(sizes.Max());
            appsRect = groups[main];
            for (int i = 0; i < groups.Count; i++)
            {
                if (i < main) reserved = Union(reserved, groups[i]);
                else if (i > main) appsRect = Union(appsRect, groups[i]);
            }
        }

        int visible = Math.Min(bar.Bottom, monitor.Bottom) - Math.Max(bar.Top, monitor.Top);
        bool autoHidden = autoHideEnabled && visible < Math.Max(4, bar.Height / 2);

        return new TaskbarGeometry(monitorId, bar, tray, appsRect, reserved, dpi, autoHidden);
    }

    private static RectI Union(RectI a, RectI b)
        => new(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

    private static RectI? Union(RectI? a, RectI b) => a is { } x ? Union(x, b) : b;
}
