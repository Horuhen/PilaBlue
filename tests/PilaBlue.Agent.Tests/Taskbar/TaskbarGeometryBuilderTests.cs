using PilaBlue.Agent.Taskbar;
using PilaBlue.Core.Geometry;

namespace PilaBlue.Agent.Tests.Taskbar;

public class TaskbarGeometryBuilderTests
{
    private static readonly RectI Bar = new(0, 1380, 2560, 1440);
    private static readonly RectI Monitor = new(0, 0, 2560, 1440);

    private static TaskbarButton App(int left, int width = 55) => new(new RectI(left, 1380, left + width, 1440), IsTray: false);

    private static TaskbarButton Tray(int left, int width = 40) => new(new RectI(left, 1380, left + width, 1440), IsTray: true);

    [Fact]
    public void Apps_IsUnionOfNonTrayButtons()
    {
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, trayWindow: null, [App(617), App(672), App(727), Tray(2173), Tray(2213)], 120, autoHideEnabled: false);
        Assert.Equal(617, g.Apps.Left);
        Assert.Equal(782, g.Apps.Right);
    }

    [Fact]
    public void TrayWindow_WinsOverTrayButtons()
    {
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, new RectI(2170, 1380, 2560, 1440), [App(617), Tray(2213)], 120, false);
        Assert.Equal(2170, g.Tray.Left);
    }

    [Fact]
    public void NoTrayWindow_UsesUnionOfTrayButtons()
    {
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(617), Tray(2400), Tray(2440)], 120, false);
        Assert.Equal(2400, g.Tray.Left);
    }

    [Fact]
    public void NoTrayAtAll_TrayIsRightEdgeOfBar()
    {
        // Secondary taskbars may have no notification area or clock.
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(617)], 120, false);
        Assert.Equal(2559, g.Tray.Left);
        Assert.False(g.Tray.IsEmpty);
    }

    [Fact]
    public void FarLeftButton_IsReservedNotApps()
    {
        // e.g. the Widgets button on the far left of a centered taskbar.
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(0, 160), App(617), App(672), App(727), Tray(2173)], 120, false);
        Assert.Equal(new RectI(0, 1380, 160, 1440), g.LeftReserved);
        Assert.Equal(617, g.Apps.Left);
    }

    [Fact]
    public void LeftAlignedTaskbar_HasNoReserved()
    {
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(0), App(55), App(110), Tray(2173)], 120, false);
        Assert.Null(g.LeftReserved);
        Assert.Equal(0, g.Apps.Left);
    }

    [Fact]
    public void NoAppButtons_AppsIsEmpty()
        => Assert.True(TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [Tray(2173)], 120, false).Apps.IsEmpty);

    [Fact]
    public void AutoHide_BarOffScreen_IsAutoHidden()
    {
        var tucked = new RectI(0, 1438, 2560, 1498);
        Assert.True(TaskbarGeometryBuilder.Build("m", tucked, Monitor, null, [App(617)], 120, autoHideEnabled: true).AutoHidden);
    }

    [Fact]
    public void AutoHide_BarShown_IsNotAutoHidden()
        => Assert.False(TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(617)], 120, autoHideEnabled: true).AutoHidden);

    [Fact]
    public void ZeroSizeButtons_AreIgnored()
    {
        var g = TaskbarGeometryBuilder.Build("m", Bar, Monitor, null, [App(617), new TaskbarButton(default, false)], 120, false);
        Assert.Equal(617, g.Apps.Left);
    }
}
