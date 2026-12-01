using PilaBlue.Core.Settings;

namespace PilaBlue.Core.State;

/// <summary>Loads and saves <c>state.json</c>.</summary>
public static class StateStore
{
    public const int MaxBytes = 256 * 1024;
    public const int MaxDevices = 64;

    /// <summary>Never throws; invalid entries are dropped and out-of-range values cleared.</summary>
    public static DeviceState Load(string path)
    {
        var loaded = JsonFile.TryRead(path, CoreJsonContext.Default.DeviceState, MaxBytes);
        var result = new DeviceState();
        foreach (var e in loaded?.Devices ?? [])
        {
            if (e is null || string.IsNullOrEmpty(e.DeviceId) || e.DeviceId.Length > SettingsValidator.MaxIdLength) continue;
            if (result.Devices.Count >= MaxDevices) break;
            result.Devices.Add(e with
            {
                Name = e.Name ?? "",
                LastPercent = e.LastPercent is >= 0 and <= 100 ? e.LastPercent : null,
            });
        }

        return result;
    }

    public static void Save(string path, DeviceState state)
        => JsonFile.WriteAtomic(path, state, CoreJsonContext.Default.DeviceState);
}
