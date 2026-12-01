using PilaBlue.Core.Devices;
using PilaBlue.Core.State;

namespace PilaBlue.Core.Tests.State;

public sealed class StateStoreTests : IDisposable
{
    private readonly TempDir dir = new();

    public void Dispose() => dir.Dispose();

    [Fact]
    public void StateStore_CorruptFile_ReturnsEmptyState()
    {
        var path = dir.File("state.json");
        File.WriteAllText(path, "[[[");
        Assert.Empty(StateStore.Load(path).Devices);
    }

    [Fact]
    public void Load_EntryWithoutNewFields_DefaultsToBluetoothNoGroup()
    {
        var path = dir.File("state.json");
        File.WriteAllText(path, """{"Devices":[{"DeviceId":"a","Name":"A","Kind":"Mouse","LastPercent":40,"IsConnected":true}]}""");
        var e = Assert.Single(StateStore.Load(path).Devices);
        Assert.Equal(DeviceTransport.Bluetooth, e.Transport);
        Assert.Null(e.GroupId);
        Assert.Null(e.MergeCandidate);
    }

    [Fact]
    public void StateStore_MissingFile_ReturnsEmptyState()
        => Assert.Empty(StateStore.Load(dir.File("nope.json")).Devices);

    [Fact]
    public void StateStore_RoundTrips()
    {
        var path = dir.File("state.json");
        var state = new DeviceState();
        state.Devices.Add(new DeviceStateEntry("dev1", "Mouse <&>", DeviceKind.Mouse, 42, true));
        StateStore.Save(path, state);

        var loaded = StateStore.Load(path);
        var e = Assert.Single(loaded.Devices);
        Assert.Equal(new DeviceStateEntry("dev1", "Mouse <&>", DeviceKind.Mouse, 42, true), e);
    }

    [Fact]
    public void StateStore_DropsInvalidEntries()
    {
        var path = dir.File("state.json");
        File.WriteAllText(path, """{"Devices":[null,{"DeviceId":"","Name":"x"},{"DeviceId":"ok","Name":"Ok","Kind":"Toaster","LastPercent":250}]}""");
        var e = Assert.Single(StateStore.Load(path).Devices);
        Assert.Equal("ok", e.DeviceId);
        Assert.Equal(DeviceKind.Generic, e.Kind);
        Assert.Null(e.LastPercent);
    }
}
