using System.Globalization;
using System.Text;
using PilaBlue.Agent.Bluetooth;
using PilaBlue.Agent.Notifications;
using PilaBlue.Agent.Receivers;
using PilaBlue.Agent.Startup;
using PilaBlue.Agent.Taskbar;
using PilaBlue.Agent.Theme;
using PilaBlue.Agent.Widget;
using PilaBlue.Core;
using PilaBlue.Core.Devices;
using PilaBlue.Core.Localization;
using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace PilaBlue.Agent;

/// <summary>Wires the agent's pieces together. Lives on the UI thread.</summary>
internal sealed class AgentHost : IDisposable
{
    private const nuint SaveStateTimer = 10;
    private const nuint RefreshTimer = 11;
    private const nuint ZOrderTimer = 12;
    private const nuint ReloadTimer = 13;
    private const nuint FirstHoldTimer = 100; // one per group, up to DeviceRegistry.MaxDevices
    private const int MaxTooltipName = 64;
    private const int MaxReloadRetries = 10;

    /// <summary>Longer than a receiver read that gets no answer (~1.6 s), so its result is in before deciding.</summary>
    private const uint ConfirmAfterReadMs = 2500;

    private readonly MessageWindow messages;
    private readonly DeviceRegistry registry;

    private readonly IBatteryProvider[] providers;
    private readonly ReceiverBatteryProvider receivers;
    private readonly ReceiverWake receiverWake;
    private readonly TimerIdPool holdTimers = new(FirstHoldTimer, DeviceRegistry.MaxDevices);

    private readonly TaskbarObserver taskbar;
    private readonly WidgetWindow widget;
    private readonly ToastNotifier toasts = new();
    private readonly FileSystemWatcher settingsWatcher;
    private bool fullscreen;
    private bool lightTaskbar;
    private bool notifiedNoFit;
    private int zorderRetries;
    private int reloadRetries;
    private (string Id, Core.Geometry.RectI Bounds)? monitorCache;

    public AgentHost()
    {
        Settings = SettingsStore.Load(AppPaths.SettingsFile);
        Strings = new Localizer(Settings.Language, CultureInfo.CurrentUICulture);
        lightTaskbar = TaskbarTheme.IsLight();

        messages = new MessageWindow();
        messages.OpenPanelRequested += () => SettingsLauncher.Open(widget?.Bounds);
        messages.ThemeChanged += () => { lightTaskbar = TaskbarTheme.IsLight(); Relayout(); };
        messages.DisplayChanged += () =>
        {
            monitorCache = null;
            taskbar?.Refresh();
        };

        widget = new WidgetWindow();
        widget.Clicked += () => SettingsLauncher.Open(widget.Bounds);
        widget.RightClicked += OnRightClick;
        widget.HoverChanged += Relayout;

        taskbar = new TaskbarObserver(messages, Settings.Widget.MonitorId);
        taskbar.Changed += () =>
        {
            monitorCache = null;
            Relayout();
        };
        taskbar.ForegroundChanged += OnForegroundChanged;

        registry = new DeviceRegistry(StateStore.Load(AppPaths.StateFile));
        receivers = new ReceiverBatteryProvider(messages.Post);
        receiverWake = new ReceiverWake(messages.Handle, ReceiverBatteryProvider.Supported);
        messages.RawInput += receiverWake.OnRawInput;
        receiverWake.Woke += receivers.RefreshAll;
        providers = [new BluetoothBatteryProvider(messages.Post), receivers];
        foreach (var p in providers)
        {
            p.ReadingChanged += OnReading;
            p.Start();
        }

        messages.Repeat(RefreshTimer, (uint)Settings.ReadIntervalMinutes * 60_000, RefreshAll);

        settingsWatcher = new FileSystemWatcher(AppPaths.DataDirectory, Path.GetFileName(AppPaths.SettingsFile))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
        };
        FileSystemEventHandler onChange = (_, _) => messages.Post(() => messages.Debounce(ReloadTimer, 300, ReloadSettings));
        settingsWatcher.Changed += onChange;
        settingsWatcher.Created += onChange;
        settingsWatcher.Renamed += (_, _) => onChange(null!, null!);
        settingsWatcher.Error += (_, e) => messages.Post(() =>
        {
            // Buffer overflow or similar: the watcher stops raising events. Restart it and reload once.
            Log.Error("Settings.Watcher", e.GetException());
            settingsWatcher.EnableRaisingEvents = false;
            settingsWatcher.EnableRaisingEvents = true;
            messages.Debounce(ReloadTimer, 300, ReloadSettings);
        });
        settingsWatcher.EnableRaisingEvents = true;

        WidgetDidNotFit += () => Notify(Strings["Toast.WidgetNoFit.Title"], Strings["Toast.WidgetNoFit.Body"]);
        _ = StartupTaskManager.ApplyAsync(Settings.StartWithWindows);

        Log.Info("Agent", $"started, data={AppPaths.DataDirectory}, language={Strings.Language}");
        Relayout();
    }

    public AppSettings Settings { get; private set; }

    public Localizer Strings { get; private set; }

    /// <summary>Raised when the widget could not be placed and the user should be told (Task 12 shows it).</summary>
    public event Action? WidgetDidNotFit;

    private void OnReading(BatteryReading reading, bool isInitialScan)
    {
        var change = registry.Apply(reading, isInitialScan, Settings);
        Log.Info("Device", $"{change.Device.Name}: {change.Device.Percent?.ToString(CultureInfo.InvariantCulture) ?? "?"}% connected={change.Device.IsConnected} kind={change.Device.Kind} widget={change.WidgetChanged} notify={change.Notify}");
        if (change.WidgetChanged) Relayout();
        if (change.Notify is { } kind) NotifyDevice(change.Device, kind);
        if (change.DisconnectPending) HoldDisconnect(change.Device.DeviceId);

        // A Bluetooth device going away may have switched to its receiver (or back): look there right away.
        if (change.ReceiverCheckNeeded) receivers.RefreshAll();

        // A receiver whose device is not visible may just be asleep: re-read it when its mouse moves.
        receiverWake.SetListening(registry.OfflineReceivers.Count > 0);
        messages.Debounce(SaveStateTimer, 2000, SaveState);
    }

    /// <summary>Waits before telling the user a device left: it may come back, or reappear through its receiver.</summary>
    private void HoldDisconnect(string groupId)
    {
        if (holdTimers.Acquire(groupId) is not { } timer)
        {
            ConfirmDisconnect(groupId); // every timer busy (cannot happen with MaxDevices groups): decide now
            return;
        }

        // At the end of the hold, read the receivers once more (a 2.4G link can take a few seconds) and
        // decide only after that read has had time to arrive.
        messages.Debounce(timer, DeviceRegistry.DisconnectHoldMs, () =>
        {
            receivers.RefreshAll();
            messages.Debounce(timer, ConfirmAfterReadMs, () =>
            {
                holdTimers.Release(groupId);
                ConfirmDisconnect(groupId);
            });
        });
    }

    private void ConfirmDisconnect(string groupId)
    {
        if (registry.ConfirmDisconnect(groupId, Settings) is { } kind
            && registry.Groups.FirstOrDefault(g => g.DeviceId == groupId) is { } group)
        {
            NotifyDevice(group, kind);
        }
    }

    private void RefreshAll()
    {
        foreach (var p in providers) p.RefreshAll();
    }

    private void NotifyDevice(TrackedDevice d, NotificationKind kind)
    {
        string title = kind switch
        {
            NotificationKind.Connected => Strings.Format("Toast.Connected", d.Name),
            NotificationKind.Disconnected => Strings.Format("Toast.Disconnected", d.Name),
            _ => Strings.Format("Toast.LowBattery", d.Name, d.Percent ?? 0),
        };
        string body = d.Percent is int p ? Strings.Format("Widget.Tooltip.Line", d.Name, p) : Strings.Format("Widget.Tooltip.Unknown", d.Name);
        toasts.Show(title, body);
    }

    private void Notify(string title, string body)
    {
        if (!Settings.Notifications.MuteAll) toasts.Show(title, body);
    }

    /// <summary>Applies a settings file written by the panel (or by hand).</summary>
    private void ReloadSettings()
    {
        var previous = Settings;
        if (!SettingsStore.TryReload(AppPaths.SettingsFile, out var loaded))
        {
            // Held by another process for a moment: keep the current settings and try again shortly.
            if (++reloadRetries <= MaxReloadRetries) messages.Debounce(ReloadTimer, 1000, ReloadSettings);
            Log.Info("Settings", $"settings file busy, retry {reloadRetries}");
            return;
        }

        reloadRetries = 0;
        Settings = loaded;
        Strings = new Localizer(Settings.Language, CultureInfo.CurrentUICulture);
        taskbar.SetMonitor(Settings.Widget.MonitorId);
        if (Settings.ReadIntervalMinutes != previous.ReadIntervalMinutes)
            messages.Repeat(RefreshTimer, (uint)Settings.ReadIntervalMinutes * 60_000, RefreshAll);
        if (Settings.StartWithWindows != previous.StartWithWindows) _ = StartupTaskManager.ApplyAsync(Settings.StartWithWindows);
        if (registry.Relink(Settings)) Relayout();
        receiverWake.SetListening(registry.OfflineReceivers.Count > 0);
        messages.Debounce(SaveStateTimer, 2000, SaveState);
        Log.Info("Settings", $"reloaded: style={Settings.IconStyle} position={Settings.Widget.Position} language={Strings.Language}");
        Relayout();
    }

    /// <summary>Measure → place → render → show. Cheap enough to call on any change.</summary>
    private void Relayout()
    {
        var devices = registry.WidgetDevices;
        var bar = taskbar.Current;
        if (bar is null || devices.Count == 0 || fullscreen)
        {
            widget.Hide();
            return;
        }

        int width = WidgetRenderer.MeasureWidth(devices.Count, Settings, bar.Dpi);
        var placement = WidgetLayout.Compute(bar, width, Settings.Widget);
        if (placement.NotifyNoFit && !notifiedNoFit)
        {
            notifiedNoFit = true;
            Log.Info("Widget", "does not fit on the taskbar");
            WidgetDidNotFit?.Invoke();
        }
        else if (placement.Kind != WidgetPlacementKind.Hidden)
        {
            notifiedNoFit = false;
        }

        var frame = WidgetRenderer.Render(devices, Settings, bar.Dpi, bar.Bar.Height, lightTaskbar, widget.IsHovered);
        widget.Update(frame, placement);
        widget.SetTooltip(TooltipText(devices));
    }

    private string TooltipText(IReadOnlyList<TrackedDevice> devices)
    {
        var sb = new StringBuilder();
        foreach (var d in devices)
        {
            if (sb.Length > 0) sb.Append("\r\n");
            var name = SafeText.Clean(d.Name, MaxTooltipName, "…");
            sb.Append(d.Percent is int p ? Strings.Format("Widget.Tooltip.Line", name, p) : Strings.Format("Widget.Tooltip.Unknown", name));
        }

        return sb.ToString();
    }

    private void OnForegroundChanged(HWND foreground)
    {
        var bar = taskbar.Current;
        bool full = bar is not null && FullscreenDetector.IsFullscreenOn(foreground, MonitorBounds(bar));
        if (full != fullscreen)
        {
            fullscreen = full;
            Relayout();
        }

        if (fullscreen) return;

        // Start/Search lift the taskbar into a shell-only band while open; re-assert a few times
        // after the transition so the widget comes back on top (see overlay-spike.md).
        widget.BringToTop();
        zorderRetries = 4;
        messages.Repeat(ZOrderTimer, 150, () =>
        {
            widget.BringToTop();
            if (--zorderRetries <= 0) messages.StopTimer(ZOrderTimer);
        });
    }

    /// <summary>Bounds of the taskbar's monitor, cached: this runs on every foreground and z-order event.</summary>
    private Core.Geometry.RectI MonitorBounds(TaskbarGeometry bar)
    {
        if (monitorCache is { } c && c.Id == bar.MonitorId) return c.Bounds;
        var bounds = Core.Monitors.MonitorCatalog.Find(bar.MonitorId)?.Bounds ?? bar.Bar;
        monitorCache = (bar.MonitorId, bounds);
        return bounds;
    }

    private void OnRightClick(int x, int y)
    {
        switch (WidgetMenu.Show(widget.Handle, x, y, Strings, Settings.Notifications.MuteAll))
        {
            case WidgetMenuCommand.Settings:
                SettingsLauncher.Open(widget.Bounds);
                break;
            case WidgetMenuCommand.ToggleMute:
                Settings.Notifications.MuteAll = !Settings.Notifications.MuteAll;
                SaveSettings();
                break;
            case WidgetMenuCommand.Exit:
                PInvoke.PostQuitMessage(0);
                break;
        }
    }

    private void SaveSettings()
    {
        try
        {
            SettingsStore.Save(AppPaths.SettingsFile, Settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Settings", ex);
        }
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

    public void Dispose()
    {
        settingsWatcher.Dispose();
        receiverWake.SetListening(false);
        foreach (var p in providers) p.Dispose();
        SaveState();
        taskbar.Dispose();
        widget.Dispose();
        messages.Dispose();
    }
}
