using PilaBlue.Agent.Taskbar;
using PilaBlue.Agent.Widget;
using PilaBlue.Core.Geometry;
using PilaBlue.Core.Settings;

namespace PilaBlue.Agent.Tests.Widget;

public class WidgetLayoutTests
{
    // A 1920×1080 monitor at 96 dpi: taskbar at the bottom, tray from x=1700, apps 700..1220.
    private static TaskbarGeometry Bar(int appsLeft = 700, int appsRight = 1220, uint dpi = 96, RectI? reserved = null, bool autoHidden = false)
        => new("mon", new RectI(0, 1032, 1920, 1080), new RectI(1700, 1032, 1920, 1080), new RectI(appsLeft, 1032, appsRight, 1080), reserved, dpi, autoHidden);

    private static WidgetSettings Settings(WidgetPosition pos = WidgetPosition.Right, WidgetNoFitBehavior noFit = WidgetNoFitBehavior.MoveToOtherSide)
        => new() { Position = pos, NoFit = noFit };

    [Fact]
    public void Right_FitsGap_SticksToTrayLeft()
    {
        var p = WidgetLayout.Compute(Bar(), 100, Settings());
        Assert.Equal(WidgetPlacementKind.Right, p.Kind);
        Assert.Equal(new RectI(1600, 1032, 1700, 1080), p.Bounds);
        Assert.False(p.NotifyNoFit);
    }

    [Fact]
    public void Left_FitsGap_SticksToBarLeft()
    {
        var p = WidgetLayout.Compute(Bar(), 100, Settings(WidgetPosition.Left));
        Assert.Equal(WidgetPlacementKind.Left, p.Kind);
        Assert.Equal(new RectI(8, 1032, 108, 1080), p.Bounds);
    }

    [Fact]
    public void Left_FitsGap_SticksAfterReserved()
    {
        var p = WidgetLayout.Compute(Bar(reserved: new RectI(0, 1032, 60, 1080)), 100, Settings(WidgetPosition.Left));
        Assert.Equal(68, p.Bounds.Left);
    }

    [Fact]
    public void Right_DoesNotFit_MovesToLeft()
    {
        var p = WidgetLayout.Compute(Bar(appsRight: 1650), 100, Settings());
        Assert.Equal(WidgetPlacementKind.Left, p.Kind);
        Assert.Equal(8, p.Bounds.Left);
        Assert.False(p.NotifyNoFit);
    }

    [Fact]
    public void Left_DoesNotFit_MovesToRight()
    {
        var p = WidgetLayout.Compute(Bar(appsLeft: 60), 100, Settings(WidgetPosition.Left));
        Assert.Equal(WidgetPlacementKind.Right, p.Kind);
    }

    [Fact]
    public void NeitherFits_HiddenAndNotifies()
    {
        var p = WidgetLayout.Compute(Bar(appsLeft: 50, appsRight: 1650), 100, Settings());
        Assert.Equal(WidgetPlacementKind.Hidden, p.Kind);
        Assert.True(p.NotifyNoFit);
    }

    [Fact]
    public void HideAndNotify_DoesNotTryOtherSide()
    {
        var p = WidgetLayout.Compute(Bar(appsRight: 1650), 100, Settings(noFit: WidgetNoFitBehavior.HideAndNotify));
        Assert.Equal(WidgetPlacementKind.Hidden, p.Kind);
        Assert.True(p.NotifyNoFit);
    }

    [Fact]
    public void ExactFit_IsAccepted()
    {
        // Right gap is [1220 + 8, 1700] = 472 px.
        Assert.Equal(WidgetPlacementKind.Right, WidgetLayout.Compute(Bar(), 472, Settings()).Kind);
        Assert.NotEqual(WidgetPlacementKind.Right, WidgetLayout.Compute(Bar(), 473, Settings()).Kind);
    }

    [Fact]
    public void MarginScalesWithDpi()
    {
        var p = WidgetLayout.Compute(Bar(dpi: 120), 100, Settings(WidgetPosition.Left));
        Assert.Equal(10, p.Bounds.Left);
    }

    [Fact]
    public void AutoHiddenBar_HiddenWithoutNotify()
    {
        var p = WidgetLayout.Compute(Bar(autoHidden: true), 100, Settings());
        Assert.Equal(WidgetPlacementKind.Hidden, p.Kind);
        Assert.False(p.NotifyNoFit);
    }

    [Fact]
    public void ZeroWidth_HiddenWithoutNotify()
    {
        var p = WidgetLayout.Compute(Bar(), 0, Settings());
        Assert.Equal(WidgetPlacementKind.Hidden, p.Kind);
        Assert.False(p.NotifyNoFit);
    }

    [Fact]
    public void HeightEqualsBarHeight()
        => Assert.Equal(48, WidgetLayout.Compute(Bar(), 100, Settings()).Bounds.Height);

    [Fact]
    public void EmptyTrayRect_HiddenWithoutNotify()
    {
        // While Explorer rebuilds the taskbar the tray can report an empty rectangle.
        var g = Bar() with { Tray = default };
        var p = WidgetLayout.Compute(g, 100, Settings());
        Assert.Equal(WidgetPlacementKind.Hidden, p.Kind);
        Assert.False(p.NotifyNoFit);
    }
}
