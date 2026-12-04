using System.Text.Json;
using System.Text.RegularExpressions;
using PilaBlue.Core.Devices;

namespace PilaBlue.Core.Settings;

/// <summary>Turns any (possibly hand-edited) settings object into a valid one.</summary>
public static partial class SettingsValidator
{
    public const int MinInterval = 1;
    public const int MaxInterval = 30;
    public const int MaxIdLength = 512;
    public const int MaxPerDeviceEntries = 256;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex ColorPattern();

    /// <summary>Returns a normalized copy; the input is not modified.</summary>
    public static AppSettings Normalize(AppSettings input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var s = Clone(input);
        var defaults = new AppSettings();

        s.ReadIntervalMinutes = Math.Clamp(s.ReadIntervalMinutes, MinInterval, MaxInterval);

        s.Language = s.Language == Languages.System || Languages.Supported.Contains(s.Language)
            ? s.Language
            : Languages.System;

        if (!Enum.IsDefined(s.IconStyle)) s.IconStyle = defaults.IconStyle;

        s.LowThreshold = Math.Clamp(s.LowThreshold, 1, 99);
        s.HighThreshold = Math.Clamp(s.HighThreshold, 1, 99);
        if (s.HighThreshold <= s.LowThreshold)
        {
            s.HighThreshold = defaults.HighThreshold;
            s.LowThreshold = defaults.LowThreshold;
        }

        var dc = new ColorSettings();
        s.Colors ??= new ColorSettings();
        s.Colors.High = ValidColor(s.Colors.High, dc.High);
        s.Colors.Medium = ValidColor(s.Colors.Medium, dc.Medium);
        s.Colors.Low = ValidColor(s.Colors.Low, dc.Low);
        s.Colors.Charging = ValidColor(s.Colors.Charging, dc.Charging);

        s.Widget ??= new WidgetSettings();
        if (!Enum.IsDefined(s.Widget.Position)) s.Widget.Position = WidgetPosition.Right;
        if (!Enum.IsDefined(s.Widget.NoFit)) s.Widget.NoFit = WidgetNoFitBehavior.MoveToOtherSide;
        if (s.Widget.MonitorId is null || s.Widget.MonitorId.Length > MaxIdLength) s.Widget.MonitorId = "";

        s.Notifications ??= new NotificationSettings();
        var perDevice = s.Notifications.PerDevice ?? [];
        s.Notifications.PerDevice = perDevice
            .Where(kv => !string.IsNullOrEmpty(kv.Key) && kv.Key.Length <= MaxIdLength && kv.Value is not null)
            .Take(MaxPerDeviceEntries)
            .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);

        s.DeviceIcons = (s.DeviceIcons ?? [])
            .Where(kv => !string.IsNullOrEmpty(kv.Key) && kv.Key.Length <= MaxIdLength && ParseKind(kv.Value) is not null)
            .Take(MaxPerDeviceEntries)
            .ToDictionary(kv => kv.Key, kv => ParseKind(kv.Value)!.Value.ToString(), StringComparer.Ordinal);

        s.SeparatedDevices = (s.SeparatedDevices ?? [])
            .Where(id => !string.IsNullOrEmpty(id) && id.Length <= MaxIdLength)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxPerDeviceEntries)
            .ToList();

        return s;
    }

    /// <summary>Parses a device kind name (case-insensitive); <c>null</c> when unknown.</summary>
    public static DeviceKind? ParseKind(string? name)
        => Enum.TryParse<DeviceKind>(name, ignoreCase: true, out var kind) && Enum.IsDefined(kind) && !int.TryParse(name, out _) ? kind : null;

    private static string ValidColor(string? value, string fallback)
        => value is not null && ColorPattern().IsMatch(value) ? value : fallback;

    private static AppSettings Clone(AppSettings s)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(s, CoreJsonContext.Default.AppSettings);
        return JsonSerializer.Deserialize(json, CoreJsonContext.Default.AppSettings) ?? new AppSettings();
    }
}
