using PilaBlue.Agent.Taskbar;
using PilaBlue.Core.Geometry;
using PilaBlue.Core.Settings;

namespace PilaBlue.Agent.Widget;

internal enum WidgetPlacementKind
{
    Right,
    Left,
    Hidden,
}

/// <param name="NotifyNoFit">The widget is hidden because it did not fit (the user may be told).</param>
internal sealed record WidgetPlacement(WidgetPlacementKind Kind, RectI Bounds, bool NotifyNoFit);

/// <summary>Decides where the widget goes on the taskbar.</summary>
internal static class WidgetLayout
{
    /// <summary>Space kept between the widget and app buttons / bar edge, in logical pixels.</summary>
    public const int Margin = 8;

    private static readonly WidgetPlacement HiddenQuietly = new(WidgetPlacementKind.Hidden, default, false);

    public static WidgetPlacement Compute(TaskbarGeometry bar, int widgetWidthPx, WidgetSettings settings)
    {
        ArgumentNullException.ThrowIfNull(bar);
        ArgumentNullException.ThrowIfNull(settings);
        if (widgetWidthPx <= 0 || bar.AutoHidden || bar.Tray.IsEmpty || bar.Bar.IsEmpty) return HiddenQuietly;

        int margin = (int)Math.Round(Margin * bar.Dpi / 96.0);

        // Right gap: between the last app button and the notification area.
        int rightGapLeft = bar.Apps.IsEmpty ? bar.Bar.Left + margin : bar.Apps.Right + margin;
        var right = Fit(rightGapLeft, bar.Tray.Left, widgetWidthPx, alignRight: true, bar.Bar);

        // Left gap: between the bar's left edge (after anything reserved there) and the first app button.
        int leftGapLeft = Math.Max(bar.Bar.Left, bar.LeftReserved?.Right ?? bar.Bar.Left) + margin;
        int leftGapRight = bar.Apps.IsEmpty ? bar.Tray.Left - margin : bar.Apps.Left - margin;
        var left = Fit(leftGapLeft, leftGapRight, widgetWidthPx, alignRight: false, bar.Bar);

        var (preferred, other, preferredKind, otherKind) = settings.Position == WidgetPosition.Left
            ? (left, right, WidgetPlacementKind.Left, WidgetPlacementKind.Right)
            : (right, left, WidgetPlacementKind.Right, WidgetPlacementKind.Left);

        if (preferred is { } p) return new WidgetPlacement(preferredKind, p, false);
        if (settings.NoFit == WidgetNoFitBehavior.MoveToOtherSide && other is { } o) return new WidgetPlacement(otherKind, o, false);
        return new WidgetPlacement(WidgetPlacementKind.Hidden, default, true);
    }

    private static RectI? Fit(int gapLeft, int gapRight, int width, bool alignRight, RectI bar)
    {
        if (gapRight - gapLeft < width) return null;
        int x = alignRight ? gapRight - width : gapLeft;
        return new RectI(x, bar.Top, x + width, bar.Bottom);
    }
}
