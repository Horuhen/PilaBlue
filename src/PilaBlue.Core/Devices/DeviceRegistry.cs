using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Core.Devices;

/// <summary>Live state of one device as tracked by the agent.</summary>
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

    public bool ShownInWidget => IsConnected && Percent is not null;
}

/// <summary>Result of applying one reading.</summary>
/// <param name="WidgetChanged">Something visible in the widget changed.</param>
/// <param name="Notify">Notification to show, already filtered by the user's mutes.</param>
public sealed record RegistryChange(TrackedDevice Device, bool WidgetChanged, NotificationKind? Notify);

/// <summary>
/// Turns provider readings into device state, widget changes and notifications.
/// Not thread-safe: call from the agent's UI thread.
/// </summary>
public sealed class DeviceRegistry
{
    public const int MaxDevices = 64;

    /// <summary>A low-battery alert re-arms once the level rises this far above the threshold.</summary>
    public const int LowBatteryHysteresis = 5;

    private readonly List<TrackedDevice> devices = [];

    public DeviceRegistry(DeviceState initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        foreach (var e in initial.Devices)
        {
            if (devices.Exists(d => d.DeviceId == e.DeviceId)) continue;
            // Connection state from a previous run is stale until a provider reports again.
            devices.Add(new TrackedDevice(e.DeviceId) { Name = e.Name, Kind = e.Kind, Percent = e.LastPercent });
        }
    }

    /// <summary>All known devices, in first-seen order.</summary>
    public IReadOnlyList<TrackedDevice> Devices => devices;

    /// <summary>Devices the widget shows, in first-seen order.</summary>
    public IReadOnlyList<TrackedDevice> WidgetDevices => devices.Where(d => d.ShownInWidget).ToList();

    public RegistryChange Apply(BatteryReading reading, bool isInitialScan, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(reading);
        ArgumentNullException.ThrowIfNull(settings);

        var device = devices.Find(d => d.DeviceId == reading.DeviceId);
        bool isNew = device is null;
        device ??= Add(reading.DeviceId);

        var before = (device.ShownInWidget, device.Percent, device.IsCharging, device.Name, device.Kind);
        bool wasConnected = device.IsConnected;

        if (!string.IsNullOrEmpty(reading.Name)) device.Name = reading.Name;
        if (isNew || reading.Kind != DeviceKind.Generic) device.Kind = reading.Kind;
        device.Percent = reading.Percent is null ? null : Math.Clamp(reading.Percent.Value, 0, 100);
        device.IsCharging = reading.IsCharging;
        device.IsConnected = reading.IsConnected;

        NotificationKind? notify = null;
        if (!wasConnected && device.IsConnected && !isInitialScan) notify = NotificationKind.Connected;
        if (wasConnected && !device.IsConnected) notify = NotificationKind.Disconnected;

        if (device.Percent is int p)
        {
            if (device.LowAlerted && p > settings.LowThreshold + LowBatteryHysteresis)
            {
                device.LowAlerted = false;
            }
            else if (!device.LowAlerted && device.IsConnected && p <= settings.LowThreshold && device.IsCharging != true)
            {
                device.LowAlerted = true;
                notify = NotificationKind.LowBattery; // more useful than "connected" when both apply
            }
        }

        if (notify is { } kind && !NotificationPolicy.Allows(settings.Notifications, device.DeviceId, kind)) notify = null;

        var after = (device.ShownInWidget, device.Percent, device.IsCharging, device.Name, device.Kind);
        bool widgetChanged = (before.ShownInWidget || after.ShownInWidget) && before != after;

        return new RegistryChange(device, widgetChanged, notify);
    }

    public DeviceState Snapshot() => new()
    {
        Devices = devices.Select(d => new DeviceStateEntry(d.DeviceId, d.Name, d.Kind, d.Percent, d.IsConnected)).ToList(),
    };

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
}
