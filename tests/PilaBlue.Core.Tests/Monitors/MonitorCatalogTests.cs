using PilaBlue.Core.Monitors;

namespace PilaBlue.Core.Tests.Monitors;

/// <summary>Runs against the real display configuration of the test machine.</summary>
public class MonitorCatalogTests
{
    [Fact]
    public void GetMonitors_ReturnsExactlyOnePrimary()
    {
        var monitors = MonitorCatalog.GetMonitors();
        Assert.NotEmpty(monitors);
        Assert.Single(monitors, m => m.IsPrimary);
    }

    [Fact]
    public void GetMonitors_IdsAreNonEmptyAndUnique()
    {
        var ids = MonitorCatalog.GetMonitors().Select(m => m.Id).ToList();
        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void GetMonitors_IdsAreStableAcrossCalls()
        => Assert.Equal(
            MonitorCatalog.GetMonitors().Select(m => m.Id),
            MonitorCatalog.GetMonitors().Select(m => m.Id));

    [Fact]
    public void GetMonitors_HaveSizeDpiAndName()
        => Assert.All(MonitorCatalog.GetMonitors(), m =>
        {
            Assert.False(m.Bounds.IsEmpty);
            Assert.True(m.Dpi >= 96);
            Assert.False(string.IsNullOrWhiteSpace(m.FriendlyName));
        });

    [Fact]
    public void Find_EmptyId_ReturnsPrimary()
        => Assert.True(MonitorCatalog.Find("")!.IsPrimary);

    [Fact]
    public void Find_UnknownId_ReturnsPrimary()
        => Assert.True(MonitorCatalog.Find("no-such-monitor")!.IsPrimary);
}
