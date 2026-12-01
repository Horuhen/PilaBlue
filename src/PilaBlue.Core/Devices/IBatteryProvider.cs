namespace PilaBlue.Core.Devices;

/// <summary>
/// A source of battery readings (Bluetooth in v1; USB receivers can be added later).
/// </summary>
public interface IBatteryProvider : IDisposable
{
    /// <summary>
    /// Raised for every new or changed reading. The flag is <c>true</c> for readings
    /// produced while enumerating the devices already present at start-up.
    /// </summary>
    event Action<BatteryReading, bool>? ReadingChanged;

    void Start();

    /// <summary>Re-reads every known device (safety net for missed events).</summary>
    void RefreshAll();
}
