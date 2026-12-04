namespace PilaBlue.Core.Devices;

/// <summary>Kind of device, used to pick its glyph.</summary>
public enum DeviceKind
{
    Generic,
    Mouse,
    Keyboard,
    Headset,
    Gamepad,
    Speaker,
    Phone,
    Pen,
}

/// <summary>How a device reaches the PC.</summary>
public enum DeviceTransport
{
    Bluetooth,
    Receiver,
}

/// <summary>One observation of a device reported by a battery provider.</summary>
/// <param name="DeviceId">Stable id (persisted).</param>
/// <param name="Name">Friendly name; empty means "unchanged".</param>
/// <param name="Percent">Battery level 0–100, or <c>null</c> when unknown.</param>
/// <param name="IsCharging"><c>null</c> when the device does not report it.</param>
/// <param name="Asleep">The receiver answered but the device did not (idle or off): keep its last state,
/// unless the same device is online through another transport. Percent and IsConnected are ignored.</param>
public sealed record BatteryReading(string DeviceId, string Name, DeviceKind Kind, int? Percent, bool? IsCharging, bool IsConnected, DeviceTransport Transport = DeviceTransport.Bluetooth, bool Asleep = false);
