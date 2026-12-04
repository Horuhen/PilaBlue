using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Core.Devices;

/// <summary>Live state of one device as tracked by the agent: a physical device, or a group of them.</summary>
public sealed class TrackedDevice
{
    internal TrackedDevice(string deviceId) => DeviceId = deviceId;

    public string DeviceId { get; }
    public string Name { get; internal set; } = "";
    public DeviceKind Kind { get; internal set; }
    public int? Percent { get; internal set; }
    public bool? IsCharging { get; internal set; }
    public bool IsConnected { get; internal set; }
    public bool LowAlerted { get; internal set; }
    public DeviceTransport Transport { get; internal set; }

    /// <summary>A provider reported this device during this run (restored entries are not linkable until then).</summary>
    internal bool SeenThisRun { get; set; }

    /// <summary>Order of the last reading, to pick the freshest member of a group.</summary>
    internal long UpdatedAt { get; set; }

    public bool ShownInWidget => IsConnected && Percent is not null;
}

/// <summary>Result of applying one reading.</summary>
/// <param name="Device">The logical device (group) the reading belongs to.</param>
/// <param name="WidgetChanged">Something visible in the widget changed.</param>
/// <param name="Notify">Notification to show, already filtered by the user's mutes.</param>
/// <param name="DisconnectPending">The group just went offline; call <see cref="DeviceRegistry.ConfirmDisconnect"/> after <see cref="DeviceRegistry.DisconnectHoldMs"/>.</param>
/// <param name="ReceiverCheckNeeded">A Bluetooth device just connected or disconnected in a way that may mean a switch to or
/// from its receiver: re-read the receivers so their state is not stale.</param>
public sealed record RegistryChange(TrackedDevice Device, bool WidgetChanged, NotificationKind? Notify, bool DisconnectPending = false, bool ReceiverCheckNeeded = false);

/// <summary>
/// Turns provider readings into device state, widget changes and notifications. Keeps physical
/// devices and computes logical groups (a Bluetooth device and its receiver counterpart) on top.
/// Not thread-safe: call from the agent's UI thread.
/// </summary>
public sealed class DeviceRegistry
{
    public const int MaxDevices = 64;

    /// <summary>A low-battery alert re-arms once the level rises this far above the threshold.</summary>
    public const int LowBatteryHysteresis = 5;

    /// <summary>How long a "disconnected" notification waits for the device (or its counterpart) to come back.</summary>
    public const int DisconnectHoldMs = 5000;

    private readonly List<TrackedDevice> devices = [];
    private readonly Dictionary<string, GroupState> groups = new(StringComparer.Ordinal);
    private LinkResult links = new(new Dictionary<string, string>(), new Dictionary<string, string>());
    private long sequence;

    public DeviceRegistry(DeviceState initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        foreach (var e in initial.Devices)
        {
            if (devices.Exists(d => d.DeviceId == e.DeviceId)) continue;
            // Connection state from a previous run is stale until a provider reports again.
            devices.Add(new TrackedDevice(e.DeviceId) { Name = e.Name, Kind = e.Kind, Percent = e.LastPercent, Transport = e.Transport });
        }
    }

    /// <summary>All known physical devices, in first-seen order.</summary>
    public IReadOnlyList<TrackedDevice> Devices => devices;

    /// <summary>Logical devices (groups), in first-seen order of their first member.</summary>
    public IReadOnlyList<TrackedDevice> Groups => devices.Select(d => GroupIdOf(d.DeviceId)).Distinct(StringComparer.Ordinal).Select(BuildGroup).ToList();

    /// <summary>Receiver devices reported this run whose group is not visible (asleep, off or never read).</summary>
    public IReadOnlyList<string> OfflineReceivers => devices
        .Where(d => d.Transport == DeviceTransport.Receiver && d.SeenThisRun && !BuildGroup(GroupIdOf(d.DeviceId)).IsConnected)
        .Select(d => d.DeviceId)
        .ToList();

    /// <summary>Groups the widget shows, in first-seen order.</summary>
    public IReadOnlyList<TrackedDevice> WidgetDevices => Groups.Where(d => d.ShownInWidget).ToList();

    public RegistryChange Apply(BatteryReading reading, bool isInitialScan, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(settings);

        var device = devices.Find(d => d.DeviceId == reading.DeviceId);
        bool isNew = device is null;
        device ??= Add(reading.DeviceId);
        var before = isNew ? default : Visible(BuildGroup(GroupIdOf(device.DeviceId)));
        bool memberWasConnected = device.IsConnected;

        if (!string.IsNullOrEmpty(reading.Name)) device.Name = reading.Name;
        if (isNew || reading.Kind != DeviceKind.Generic) device.Kind = reading.Kind;
        device.Transport = reading.Transport;
        if (reading.Asleep)
        {
            // Idle or off: nothing new to show. It cannot be in use if its counterpart is online.
            string current = GroupIdOf(device.DeviceId);
            bool otherOnline = devices.Exists(d => d != device && d.IsConnected && GroupIdOf(d.DeviceId) == current);
            device.IsConnected = device.IsConnected && !otherOnline;
        }
        else
        {
            device.Percent = reading.Percent is null ? null : Math.Clamp(reading.Percent.Value, 0, 100);
            device.IsCharging = reading.IsCharging;
            device.IsConnected = reading.IsConnected;
            device.UpdatedAt = ++sequence;
        }

        string groupId = GroupIdOf(device.DeviceId);
        if (!device.SeenThisRun)
        {
            device.SeenThisRun = true;
            Link(settings, skipDeviceId: device.DeviceId);
            groupId = GroupIdOf(device.DeviceId);
        }

        if (!groups.TryGetValue(groupId, out var state)) groups[groupId] = state = new GroupState();
        var group = BuildGroup(groupId);

        NotificationKind? notify = null;
        bool pending = false;
        if (!state.Connected && group.IsConnected)
        {
            if (state.PendingDisconnect) state.PendingDisconnect = false; // back within the hold: nothing to tell
            else if (!isInitialScan) notify = NotificationKind.Connected;
        }
        else if (state.Connected && !group.IsConnected)
        {
            state.PendingDisconnect = true;
            pending = true;
        }

        state.Connected = group.IsConnected;

        if (group.Percent is int p)
        {
            if (state.LowAlerted && p > settings.LowThreshold + LowBatteryHysteresis)
            {
                state.LowAlerted = false;
            }
            else if (!state.LowAlerted && group.IsConnected && p <= settings.LowThreshold && group.IsCharging != true)
            {
                state.LowAlerted = true;
                notify = NotificationKind.LowBattery; // more useful than "connected" when both apply
            }
        }

        group.LowAlerted = state.LowAlerted;
        if (notify is { } kind && !NotificationPolicy.Allows(settings.Notifications, groupId, kind)) notify = null;

        var after = Visible(group);
        bool widgetChanged = (before.Shown || after.Shown) && before != after;

        // Bluetooth went away (maybe now on the receiver), or came back while a receiver member still looks connected.
        bool receiverCheck = reading.Transport == DeviceTransport.Bluetooth && !isNew
            && ((memberWasConnected && !device.IsConnected)
                || (!memberWasConnected && device.IsConnected
                    && devices.Exists(d => d.Transport == DeviceTransport.Receiver && d.IsConnected && GroupIdOf(d.DeviceId) == groupId)));

        return new RegistryChange(group, widgetChanged, notify, pending, receiverCheck);
    }

    /// <summary>Called when the hold after a disconnection ends: notifies only if the group is still offline.</summary>
    public NotificationKind? ConfirmDisconnect(string groupId, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!groups.TryGetValue(groupId, out var state) || !state.PendingDisconnect) return null;
        state.PendingDisconnect = false;
        if (BuildGroup(groupId).IsConnected) return null;
        return NotificationPolicy.Allows(settings.Notifications, groupId, NotificationKind.Disconnected) ? NotificationKind.Disconnected : null;
    }

    /// <summary>Recomputes the groups, e.g. after the user separated or joined devices.</summary>
    /// <returns><c>true</c> when the widget content changed.</returns>
    public bool Relink(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var before = WidgetDevices.Select(Visible).ToList();
        Link(settings, skipDeviceId: null);
        return !before.SequenceEqual(WidgetDevices.Select(Visible));
    }

    public DeviceState Snapshot() => new()
    {
        Devices = devices.Select(d => new DeviceStateEntry(
            d.DeviceId, d.Name, d.Kind, d.Percent, d.IsConnected, d.Transport,
            links.GroupOf.TryGetValue(d.DeviceId, out var g) ? g : null,
            links.Partner.TryGetValue(d.DeviceId, out var p) ? p : null)).ToList(),
    };

    private string GroupIdOf(string deviceId) => links.GroupOf.TryGetValue(deviceId, out var g) ? g : deviceId;

    private void Link(AppSettings settings, string? skipDeviceId)
    {
        links = DeviceLinker.Link(
            devices.Where(d => d.SeenThisRun).Select(d => new LinkCandidate(d.DeviceId, d.Name, d.Transport)),
            settings.SeparatedDevices);

        // Groups that appear through relinking start from their current state, so they raise no notifications.
        // The group of the device being applied is left out: Apply evaluates its transition itself.
        string? skipGroup = skipDeviceId is null ? null : GroupIdOf(skipDeviceId);
        foreach (var id in devices.Select(d => GroupIdOf(d.DeviceId)).Distinct(StringComparer.Ordinal))
        {
            if (id == skipGroup || groups.ContainsKey(id)) continue;
            groups[id] = new GroupState { Connected = BuildGroup(id).IsConnected };
        }
    }

    private TrackedDevice BuildGroup(string groupId)
    {
        var members = devices.Where(d => GroupIdOf(d.DeviceId) == groupId).ToList();
        var primary = members.Find(d => d.DeviceId == groupId) ?? members[0];
        var freshest = members.Where(d => d.IsConnected).DefaultIfEmpty().MaxBy(d => d?.UpdatedAt ?? -1)
            ?? members.MaxBy(d => d.UpdatedAt)!;

        return new TrackedDevice(groupId)
        {
            Name = primary.Name,
            Kind = primary.Kind,
            Percent = freshest.Percent,
            IsCharging = freshest.IsCharging,
            IsConnected = members.Exists(d => d.IsConnected),
            Transport = freshest.Transport,
            LowAlerted = groups.TryGetValue(groupId, out var s) && s.LowAlerted,
        };
    }

    private static (bool Shown, int? Percent, bool? Charging, string Name, DeviceKind Kind) Visible(TrackedDevice d)
        => (d.ShownInWidget, d.Percent, d.IsCharging, d.Name, d.Kind);

    private TrackedDevice Add(string id)
    {
        var device = new TrackedDevice(id);
        devices.Add(device);
        if (devices.Count > MaxDevices)
        {
            var oldest = devices.Find(d => !d.IsConnected && d != device) ?? devices[0];
            devices.Remove(oldest);
        }

        return device;
    }

    private sealed class GroupState
    {
        public bool Connected { get; set; }
        public bool PendingDisconnect { get; set; }
        public bool LowAlerted { get; set; }
    }
}
