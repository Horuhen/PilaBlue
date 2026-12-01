using Microsoft.UI.Dispatching;
using PilaBlue.Core;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Settings;

/// <summary>
/// The panel's view of settings.json and state.json. Every change is saved after a short
/// pause (no Save button); the agent picks the file up on its own.
/// </summary>
internal sealed class SettingsSession : IDisposable
{
    private readonly DispatcherQueueTimer saveTimer;
    private readonly FileSystemWatcher stateWatcher;

    public SettingsSession(DispatcherQueue dispatcher)
    {
        Current = SettingsStore.Load(AppPaths.SettingsFile);
        KnownDevices = StateStore.Load(AppPaths.StateFile).Devices;

        saveTimer = dispatcher.CreateTimer();
        saveTimer.Interval = TimeSpan.FromMilliseconds(300);
        saveTimer.IsRepeating = false;
        saveTimer.Tick += (_, _) => Save();

        stateWatcher = new FileSystemWatcher(AppPaths.DataDirectory, Path.GetFileName(AppPaths.StateFile))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        FileSystemEventHandler reload = (_, _) => dispatcher.TryEnqueue(() =>
        {
            KnownDevices = StateStore.Load(AppPaths.StateFile).Devices;
            DevicesChanged?.Invoke();
        });
        stateWatcher.Changed += reload;
        stateWatcher.Created += reload;
        stateWatcher.Renamed += (s, e) => reload(s, e);
    }

    public AppSettings Current { get; }

    public IReadOnlyList<DeviceStateEntry> KnownDevices { get; private set; }

    public event Action? DevicesChanged;

    /// <summary>Call after changing <see cref="Current"/>; saves after 300 ms of quiet.</summary>
    public void Changed()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }

    /// <summary>Saves immediately (used when the panel closes).</summary>
    public void Flush()
    {
        if (!saveTimer.IsRunning) return;
        saveTimer.Stop();
        Save();
    }

    private void Save()
    {
        try
        {
            SettingsStore.Save(AppPaths.SettingsFile, Current);
        }
        catch (IOException)
        {
            // Another writer won the race; the next change saves again.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        Flush();
        stateWatcher.Dispose();
    }
}
