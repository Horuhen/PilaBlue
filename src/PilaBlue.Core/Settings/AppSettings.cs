using System.Text.Json.Serialization;
using PilaBlue.Core.Devices;

namespace PilaBlue.Core.Settings;

/// <summary>How each device's battery is drawn.</summary>
public enum IconStyle
{
    BatteryWithPercent,
    IconOnly,
    NumberOnly,
}

/// <summary>Which side of the taskbar the widget prefers.</summary>
public enum WidgetPosition
{
    Right,
    Left,
}

/// <summary>What to do when the widget does not fit in its gap.</summary>
public enum WidgetNoFitBehavior
{
    MoveToOtherSide,
    HideAndNotify,
}

/// <summary>User configuration, persisted as <c>settings.json</c>.</summary>
public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;

    /// <summary><c>"system"</c> or one of <see cref="Languages.Supported"/>.</summary>
    public string Language { get; set; } = "system";

    public bool StartWithWindows { get; set; } = true;

    public int ReadIntervalMinutes { get; set; } = 5;

    [JsonConverter(typeof(TolerantEnumConverter<IconStyle>))]
    public IconStyle IconStyle { get; set; } = IconStyle.BatteryWithPercent;

    /// <summary>Levels above this percent use the high color.</summary>
    public int HighThreshold { get; set; } = 50;

    /// <summary>Levels at or below this percent use the low color and trigger the low-battery alert.</summary>
    public int LowThreshold { get; set; } = 20;

    public ColorSettings Colors { get; set; } = new();

    public WidgetSettings Widget { get; set; } = new();

    public NotificationSettings Notifications { get; set; } = new();

    /// <summary>Icon chosen by the user per device id (a <see cref="DeviceKind"/> name); absent means detected.</summary>
    public Dictionary<string, string> DeviceIcons { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Receiver device ids the user split from their Bluetooth counterpart.</summary>
    public List<string> SeparatedDevices { get; set; } = [];

    /// <summary>The icon to draw for a device: the user's choice, else the detected kind.</summary>
    public DeviceKind IconFor(string deviceId, DeviceKind detected)
        => DeviceIcons.TryGetValue(deviceId, out var name) && SettingsValidator.ParseKind(name) is { } chosen ? chosen : detected;
}

public sealed class ColorSettings
{
    public string High { get; set; } = "#2EA043";
    public string Medium { get; set; } = "#D29922";
    public string Low { get; set; } = "#E5534B";
    public string Charging { get; set; } = "#3B82F6";
}

public sealed class WidgetSettings
{
    [JsonConverter(typeof(TolerantEnumConverter<WidgetPosition>))]
    public WidgetPosition Position { get; set; } = WidgetPosition.Right;

    /// <summary>Stable monitor id; empty means the primary monitor.</summary>
    public string MonitorId { get; set; } = "";

    [JsonConverter(typeof(TolerantEnumConverter<WidgetNoFitBehavior>))]
    public WidgetNoFitBehavior NoFit { get; set; } = WidgetNoFitBehavior.MoveToOtherSide;
}

public sealed class NotificationSettings
{
    public bool MuteAll { get; set; }
    public bool Connected { get; set; } = true;
    public bool Disconnected { get; set; } = true;
    public bool LowBattery { get; set; } = true;

    /// <summary>Per-device mutes, keyed by device id.</summary>
    public Dictionary<string, DeviceMute> PerDevice { get; set; } = new(StringComparer.Ordinal);
}

/// <summary>Per-device mutes; <c>true</c> means muted.</summary>
public sealed class DeviceMute
{
    public bool Connected { get; set; }
    public bool Disconnected { get; set; }
    public bool LowBattery { get; set; }

    public bool Muted(Notifications.NotificationKind kind) => kind switch
    {
        Notifications.NotificationKind.Connected => Connected,
        Notifications.NotificationKind.Disconnected => Disconnected,
        Notifications.NotificationKind.LowBattery => LowBattery,
        _ => false,
    };
}
