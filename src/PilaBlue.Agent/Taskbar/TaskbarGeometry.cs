using PilaBlue.Core.Geometry;

namespace PilaBlue.Agent.Taskbar;

/// <summary>Where things are on one monitor's taskbar, in physical pixels.</summary>
/// <param name="Bar">The whole taskbar.</param>
/// <param name="Tray">Notification area (its left edge is the <c>^</c> chevron).</param>
/// <param name="Apps">Union of Start, Search, Task View and app buttons.</param>
/// <param name="LeftReserved">Anything pinned to the far left (e.g. the Widgets button), if present.</param>
/// <param name="AutoHidden">The taskbar is auto-hidden and currently tucked away.</param>
internal sealed record TaskbarGeometry(string MonitorId, RectI Bar, RectI Tray, RectI Apps, RectI? LeftReserved, uint Dpi, bool AutoHidden);
