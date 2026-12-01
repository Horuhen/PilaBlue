using System.Globalization;
using PilaBlue.Agent.Bluetooth;
using PilaBlue.Core;
using PilaBlue.Core.Devices;
using PilaBlue.Core.Localization;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;

namespace PilaBlue.Agent;

/// <summary>Wires the agent's pieces together. Lives on the UI thread.</summary>
internal sealed class AgentHost : IDisposable
{
    private const nuint SaveStateTimer = 10;
    private const nuint RefreshTimer = 11;

    private readonly MessageWindow messages;
    private readonly DeviceRegistry registry;
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1859", Justification = "Providers are pluggable; USB receivers arrive in v2.")]
    private readonly IBatteryProvider provider;

    public AgentHost()
    {
        Settings = SettingsStore.Load(AppPaths.SettingsFile);
        Strings = new Localizer(Settings.Language, CultureInfo.CurrentUICulture);
        messages = new MessageWindow();
        messages.OpenPanelRequested += OnOpenPanelRequested;

        registry = new DeviceRegistry(StateStore.Load(AppPaths.StateFile));
        provider = new BluetoothBatteryProvider(messages.Post);
        provider.ReadingChanged += OnReading;
        provider.Start();
        messages.Repeat(RefreshTimer, (uint)Settings.ReadIntervalMinutes * 60_000, provider.RefreshAll);

        Log.Info("Agent", $"started, data={AppPaths.DataDirectory}, language={Strings.Language}");
    }

    public AppSettings Settings { get; private set; }

    public Localizer Strings { get; private set; }

    /// <summary>Raised (UI thread) when what the widget shows has changed.</summary>
    public event Action? WidgetDevicesChanged;

    public IReadOnlyList<TrackedDevice> WidgetDevices => registry.WidgetDevices;

    private void OnReading(BatteryReading reading, bool isInitialScan)
    {
        var change = registry.Apply(reading, isInitialScan, Settings);
        Log.Info("Device", $"{change.Device.Name}: {change.Device.Percent?.ToString(CultureInfo.InvariantCulture) ?? "?"}% connected={change.Device.IsConnected} kind={change.Device.Kind} widget={change.WidgetChanged} notify={change.Notify}");
        if (change.WidgetChanged) WidgetDevicesChanged?.Invoke();
        messages.Debounce(SaveStateTimer, 2000, SaveState);
    }

    private void SaveState()
    {
        try
        {
            StateStore.Save(AppPaths.StateFile, registry.Snapshot());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("State", ex);
        }
    }

    private void OnOpenPanelRequested()
    {
        Log.Info("Agent", "OpenPanelRequested");
        SettingsLauncher.Open(anchor: null);
    }

    public void Dispose()
    {
        provider.Dispose();
        SaveState();
        messages.Dispose();
    }
}
