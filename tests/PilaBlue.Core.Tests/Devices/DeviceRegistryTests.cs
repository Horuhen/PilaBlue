using PilaBlue.Core.Devices;
using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Core.Tests.Devices;

public class DeviceRegistryTests
{
    private readonly AppSettings settings = new();

    private static BatteryReading Mouse(int? percent, bool connected = true, string id = "dev1", string name = "R5 Ultra Mouse")
        => new(id, name, DeviceKind.Mouse, percent, null, connected);

    [Fact]
    public void InitialScan_DoesNotNotifyConnected()
    {
        var reg = new DeviceRegistry(new DeviceState());
        var change = reg.Apply(Mouse(60), isInitialScan: true, settings);
        Assert.Null(change.Notify);
        Assert.True(change.WidgetChanged);
        Assert.True(change.Device.ShownInWidget);
    }

    [Fact]
    public void ConnectAfterInitialScan_NotifiesConnected()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60, connected: false), true, settings);
        Assert.Equal(NotificationKind.Connected, reg.Apply(Mouse(60), false, settings).Notify);
    }

    [Fact]
    public void Disconnect_LeavesWidgetAndNotifiesDisconnected()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        var change = reg.Apply(Mouse(60, connected: false), false, settings);
        Assert.Equal(NotificationKind.Disconnected, change.Notify);
        Assert.True(change.WidgetChanged);
        Assert.False(change.Device.ShownInWidget);
        Assert.Empty(reg.WidgetDevices);
    }

    [Fact]
    public void LowBattery_NotifiesOnceUntilAboveThresholdPlus5()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(21), true, settings);
        Assert.Equal(NotificationKind.LowBattery, reg.Apply(Mouse(20), false, settings).Notify);
        Assert.Null(reg.Apply(Mouse(19), false, settings).Notify);
        Assert.Null(reg.Apply(Mouse(24), false, settings).Notify);
        Assert.Null(reg.Apply(Mouse(20), false, settings).Notify);   // 24 did not re-arm
        Assert.Null(reg.Apply(Mouse(26), false, settings).Notify);   // re-armed
        Assert.Equal(NotificationKind.LowBattery, reg.Apply(Mouse(20), false, settings).Notify);
    }

    [Fact]
    public void LowBattery_AtInitialScan_StillNotifies()
    {
        var reg = new DeviceRegistry(new DeviceState());
        Assert.Equal(NotificationKind.LowBattery, reg.Apply(Mouse(10), true, settings).Notify);
        Assert.Null(reg.Apply(Mouse(10), false, settings).Notify);
    }

    [Fact]
    public void LowBattery_WhileDisconnected_DoesNotNotify()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60, connected: false), true, settings);
        Assert.Null(reg.Apply(Mouse(10, connected: false), false, settings).Notify);
    }

    [Fact]
    public void UnknownPercent_NotShownInWidget()
    {
        var reg = new DeviceRegistry(new DeviceState());
        var change = reg.Apply(Mouse(null), true, settings);
        Assert.False(change.Device.ShownInWidget);
        Assert.False(change.WidgetChanged);
        Assert.Empty(reg.WidgetDevices);
    }

    [Fact]
    public void SamePercentAgain_WidgetNotChanged()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        Assert.False(reg.Apply(Mouse(60), false, settings).WidgetChanged);
        Assert.True(reg.Apply(Mouse(59), false, settings).WidgetChanged);
    }

    [Fact]
    public void WidgetDevices_KeepFirstSeenOrder()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60, id: "b", name: "B"), true, settings);
        reg.Apply(Mouse(60, id: "a", name: "A"), true, settings);
        reg.Apply(Mouse(55, id: "b", name: "B"), false, settings);
        Assert.Equal(["b", "a"], reg.WidgetDevices.Select(d => d.DeviceId));
    }

    [Fact]
    public void MutedDevice_NotifyIsNull()
    {
        settings.Notifications.PerDevice["dev1"] = new DeviceMute { Connected = true };
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60, connected: false), true, settings);
        Assert.Null(reg.Apply(Mouse(60), false, settings).Notify);
    }

    [Fact]
    public void Snapshot_ThenNewRegistry_PreservesDevices()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60, id: "b", name: "B"), true, settings);
        reg.Apply(Mouse(40, id: "a", name: "A"), true, settings);

        var restored = new DeviceRegistry(reg.Snapshot());

        Assert.Equal(["b", "a"], restored.Devices.Select(d => d.DeviceId));
        Assert.Equal(40, restored.Devices[1].Percent);
        Assert.Equal(DeviceKind.Mouse, restored.Devices[1].Kind);
        // Connection state from a previous run is stale until the provider reports again.
        Assert.All(restored.Devices, d => Assert.False(d.IsConnected));
    }

    [Fact]
    public void MoreThan64Devices_DropsOldestDisconnected()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(50, connected: false, id: "old"), true, settings);
        reg.Apply(Mouse(50, connected: true, id: "keep"), true, settings);
        for (int i = 0; i < 63; i++) reg.Apply(Mouse(50, connected: false, id: $"d{i}"), true, settings);

        Assert.Equal(64, reg.Devices.Count);
        Assert.DoesNotContain(reg.Devices, d => d.DeviceId == "old");
        Assert.Contains(reg.Devices, d => d.DeviceId == "keep");
    }

    [Fact]
    public void EmptyName_KeepsPreviousName()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        reg.Apply(Mouse(60, name: ""), false, settings);
        Assert.Equal("R5 Ultra Mouse", reg.Devices[0].Name);
    }
}
