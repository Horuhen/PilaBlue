using PilaBlue.Core.Settings;

namespace PilaBlue.Core.Notifications;

public enum NotificationKind
{
    Connected,
    Disconnected,
    LowBattery,
}

/// <summary>Decides whether a notification may be shown, given the user's mutes.</summary>
public static class NotificationPolicy
{
    public static bool Allows(NotificationSettings n, string deviceId, NotificationKind kind)
    {
        ArgumentNullException.ThrowIfNull(n);
        if (n.MuteAll) return false;

        bool globalOn = kind switch
        {
            NotificationKind.Connected => n.Connected,
            NotificationKind.Disconnected => n.Disconnected,
            NotificationKind.LowBattery => n.LowBattery,
            _ => false,
        };
        if (!globalOn) return false;

        return !(n.PerDevice.TryGetValue(deviceId, out var mute) && mute.Muted(kind));
    }
}
