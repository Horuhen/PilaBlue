using PilaBlue.Core.Devices;
using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Core.Tests.Devices;

public class DeviceRegistryTests
{
    private readonly AppSettings settings = new();

    private static BatteryReading Mouse(int? percent, bool connected = true, string id = "dev1", string name = "Sample Mouse")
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

    private static BatteryReading Rx(int? percent, bool connected = true, string id = "rx1", string name = "Sample Mouse 2.4G")
        => new(id, name, DeviceKind.Mouse, percent, null, connected, DeviceTransport.Receiver);

    [Fact]
    public void Disconnect_LeavesWidgetAndHoldsNotification()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        var change = reg.Apply(Mouse(60, connected: false), false, settings);
        Assert.Null(change.Notify);
        Assert.True(change.DisconnectPending);
        Assert.True(change.WidgetChanged);
        Assert.False(change.Device.ShownInWidget);
        Assert.Empty(reg.WidgetDevices);
    }

    [Fact]
    public void Disconnect_IsPendingThenConfirmed()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        Assert.True(reg.Apply(Mouse(60, connected: false), false, settings).DisconnectPending);
        Assert.Equal(NotificationKind.Disconnected, reg.ConfirmDisconnect("dev1", settings));
        Assert.Null(reg.ConfirmDisconnect("dev1", settings));
    }

    [Fact]
    public void QuickReconnect_NoNotifications()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(60), true, settings);
        reg.Apply(Mouse(60, connected: false), false, settings);
        Assert.Null(reg.Apply(Mouse(60), false, settings).Notify);
        Assert.Null(reg.ConfirmDisconnect("dev1", settings));
    }

    [Fact]
    public void ModeSwitch_BluetoothToReceiver_SingleGroupNoNotifications()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38), true, settings);
        var off = reg.Apply(Mouse(38, connected: false), false, settings);
        Assert.Null(off.Notify);
        var on = reg.Apply(Rx(37), false, settings);
        Assert.Null(on.Notify);
        var g = Assert.Single(reg.Groups);
        Assert.Equal("dev1", g.DeviceId);
        Assert.Equal("Sample Mouse", g.Name);
        Assert.Equal(37, g.Percent);
        Assert.Equal(DeviceTransport.Receiver, g.Transport);
        Assert.True(g.IsConnected);
        Assert.Null(reg.ConfirmDisconnect("dev1", settings));
    }

    [Fact]
    public void BluetoothMemberDisconnects_WhileGroupOnline_AsksForReceiverCheck()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Rx(37), true, settings);
        reg.Apply(Mouse(38), true, settings);   // switched back to Bluetooth; receiver still marked connected
        var off = reg.Apply(Mouse(38, connected: false), false, settings);
        Assert.False(off.DisconnectPending);    // the stale receiver member keeps the group online
        Assert.True(off.ReceiverCheckNeeded);
    }

    [Fact]
    public void BluetoothMemberConnects_WithReceiverMemberConnected_AsksForReceiverCheck()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37), true, settings);
        Assert.True(reg.Apply(Mouse(38), false, settings).ReceiverCheckNeeded);
    }

    [Fact]
    public void RepeatedBluetoothDisconnected_DoesNotAskForReceiverCheck()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        Assert.False(reg.Apply(Mouse(38, connected: false), false, settings).ReceiverCheckNeeded);
    }

    private static BatteryReading RxAsleep(string id = "rx1", string name = "Sample Mouse 2.4G")
        => new(id, name, DeviceKind.Mouse, null, null, false, DeviceTransport.Receiver, Asleep: true);

    [Fact]
    public void AsleepReading_AfterConnected_KeepsConnectedAndPercent()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Rx(37), true, settings);
        var change = reg.Apply(RxAsleep(), false, settings);
        Assert.Null(change.Notify);
        Assert.False(change.DisconnectPending);
        Assert.True(change.Device.IsConnected);
        Assert.Equal(37, change.Device.Percent);
    }

    [Fact]
    public void AsleepReading_WhileBluetoothMemberConnected_ReceiverGoesOffline()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Rx(37), true, settings);
        reg.Apply(Mouse(38), false, settings);           // switched to Bluetooth
        var change = reg.Apply(RxAsleep(), false, settings);
        Assert.Null(change.Notify);
        Assert.Equal(DeviceTransport.Bluetooth, change.Device.Transport);
        Assert.False(reg.Devices.Single(d => d.DeviceId == "rx1").IsConnected);
    }

    [Fact]
    public void AsleepReading_NeverConnected_StaysOffline()
    {
        var reg = new DeviceRegistry(new DeviceState());
        var change = reg.Apply(RxAsleep(), true, settings);
        Assert.False(change.Device.IsConnected);
        Assert.False(change.Device.ShownInWidget);
    }

    [Fact]
    public void OfflineReceivers_ListsReceiversWhoseGroupIsOffline()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(RxAsleep(), true, settings);
        Assert.Equal(["rx1"], reg.OfflineReceivers);
        reg.Apply(Mouse(38), false, settings);           // visible through Bluetooth: no need to watch the receiver
        Assert.Empty(reg.OfflineReceivers);
    }

    [Fact]
    public void SeparatedReceiver_TwoGroups()
    {
        settings.SeparatedDevices.Add("rx1");
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37), true, settings);
        Assert.Equal(2, reg.Groups.Count);
    }

    [Fact]
    public void Relink_AfterSeparating_SplitsGroup()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37), true, settings);
        Assert.Single(reg.Groups);
        settings.SeparatedDevices.Add("rx1");
        Assert.True(reg.Relink(settings));
        Assert.Equal(2, reg.Groups.Count);
    }

    [Fact]
    public void RestoredFromStateOnly_DoesNotBlockLinking()
    {
        var state = new DeviceState();
        state.Devices.Add(new DeviceStateEntry("bt_old", "Sample Mouse", DeviceKind.Mouse, 50, false));
        var reg = new DeviceRegistry(state);
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37), true, settings);
        Assert.Contains(reg.Groups, g => g.DeviceId == "dev1" && g.Percent == 37);
        Assert.Contains(reg.Groups, g => g.DeviceId == "bt_old");
        Assert.Equal(2, reg.Groups.Count);
    }

    [Fact]
    public void GroupMuteUsesGroupId()
    {
        settings.Notifications.PerDevice["dev1"] = new DeviceMute { Connected = true };
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37, connected: false), true, settings);
        Assert.Null(reg.Apply(Rx(37), false, settings).Notify);
    }

    [Fact]
    public void Snapshot_WritesTransportGroupAndCandidate()
    {
        var reg = new DeviceRegistry(new DeviceState());
        reg.Apply(Mouse(38, connected: false), true, settings);
        reg.Apply(Rx(37), true, settings);
        var rx = reg.Snapshot().Devices.Single(e => e.DeviceId == "rx1");
        Assert.Equal(DeviceTransport.Receiver, rx.Transport);
        Assert.Equal("dev1", rx.GroupId);
        Assert.Equal("dev1", rx.MergeCandidate);

        settings.SeparatedDevices.Add("rx1");
        reg.Relink(settings);
        var separated = reg.Snapshot().Devices.Single(e => e.DeviceId == "rx1");
        Assert.Null(separated.GroupId);
        Assert.Equal("dev1", separated.MergeCandidate);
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
        Assert.Equal("Sample Mouse", reg.Devices[0].Name);
    }
}
