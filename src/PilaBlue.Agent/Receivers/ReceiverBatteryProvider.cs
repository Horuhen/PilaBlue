using System.Globalization;
using PilaBlue.Core.Devices;
using Windows.Devices.Enumeration;

namespace PilaBlue.Agent.Receivers;

/// <summary>A USB receiver model whose battery query is known.</summary>
internal sealed record SupportedReceiver(ushort VendorId, ushort ProductId, DeviceKind Kind);

/// <summary>
/// Reads battery levels of wireless devices through their USB receiver (see <see cref="ReceiverProtocol"/>).
/// Event driven: a watcher reports receivers arriving and leaving; reads also happen on <see cref="RefreshAll"/>.
/// Readings are raised on the UI thread through <paramref name="post"/>.
/// </summary>
internal sealed class ReceiverBatteryProvider(Action<Action> post) : IBatteryProvider
{
    internal static readonly SupportedReceiver[] Supported = [new(0x373E, 0x0047, DeviceKind.Mouse)];

    private const string VendorKey = "System.DeviceInterface.Hid.VendorId";
    private const string ProductKey = "System.DeviceInterface.Hid.ProductId";
    private static readonly WinRTStringList Properties = new(VendorKey, ProductKey);

    private readonly Lock gate = new();
    private readonly Dictionary<string, Receiver> receivers = new(StringComparer.OrdinalIgnoreCase);
    private DeviceWatcher? watcher;
    private bool enumerationCompleted;
    private bool disposed;

    public event Action<BatteryReading, bool>? ReadingChanged;

    public void Start()
    {
        watcher = DeviceInformation.CreateWatcher(Selector(), Properties, DeviceInformationKind.DeviceInterface);
        watcher.Added += (_, info) => OnAdded(info);
        watcher.Removed += (_, update) => OnRemoved(update.Id);
        watcher.EnumerationCompleted += (_, _) => { lock (gate) enumerationCompleted = true; };
        watcher.Stopped += (_, _) => Log.Info("Receiver", $"watcher stopped: {watcher?.Status}");
        watcher.Start();
    }

    public void RefreshAll()
    {
        Receiver[] all;
        lock (gate) all = [.. receivers.Values];
        foreach (var r in all) Read(r, initial: false);
    }

    public void Dispose()
    {
        disposed = true;
        if (watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted }) watcher.Stop();
    }

    private static string Selector()
    {
        var models = string.Join(" OR ", Supported.Select(s =>
            string.Create(CultureInfo.InvariantCulture, $"({VendorKey}:={s.VendorId} AND {ProductKey}:={s.ProductId})")));
        return $"""System.Devices.InterfaceClassGuid:="{"{4D1E55B2-F16F-11CF-88CB-001111000030}"}" AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True AND ({models})""";
    }

    private void OnAdded(DeviceInformation info)
    {
        if (!info.Properties.TryGetValue(VendorKey, out var v) || !info.Properties.TryGetValue(ProductKey, out var p) || v is null || p is null) return;
        int vid = Convert.ToInt32(v, CultureInfo.InvariantCulture), pid = Convert.ToInt32(p, CultureInfo.InvariantCulture);
        var model = Array.Find(Supported, s => s.VendorId == vid && s.ProductId == pid);
        if (model is null) return;

        bool initial;
        lock (gate) initial = !enumerationCompleted;
        string path = info.Id, name = info.Name;
        _ = Task.Run(() =>
        {
            // Only one collection of the receiver carries the battery feature report.
            if (disposed || !HidFeatureChannel.IsBatteryCollection(path)) return;
            var r = new Receiver(path, string.Create(CultureInfo.InvariantCulture, $"USBRX\\VID_{vid:X4}&PID_{pid:X4}"), name, model.Kind);
            lock (gate) receivers[path] = r;
            Log.Info("Receiver", $"found {r.Id}");
            Read(r, initial);
        });
    }

    private void OnRemoved(string path)
    {
        Receiver? r;
        lock (gate)
        {
            if (!receivers.Remove(path, out r)) return;
        }

        Publish(r, new ReceiverRead.Disconnected(), initial: false);
    }

    private void Read(Receiver r, bool initial) => _ = Task.Run(async () =>
    {
        await r.Busy.WaitAsync().ConfigureAwait(false); // never two queries to one receiver at once
        try
        {
            if (disposed) return;
            using var channel = HidFeatureChannel.Open(r.Path);
            var result = channel is null ? new ReceiverRead.Disconnected() : ReceiverProtocol.ReadBattery(channel, Thread.Sleep);
            Log.Info("Receiver", $"read {r.Id}: {(channel is null ? "cannot open" : result)}");
            Publish(r, result, initial);
        }
        catch (Exception ex)
        {
            // Fire-and-forget: a failed read is retried on the next refresh.
            Log.Error("Receiver.Read", ex);
        }
        finally
        {
            r.Busy.Release();
        }
    });

    private void Publish(Receiver r, ReceiverRead result, bool initial)
    {
        if (disposed) return;
        BatteryReading reading;
        switch (result)
        {
            case ReceiverRead.Battery b:
                // The first answer after start-up (often when a sleeping mouse first moves) is part of the
                // initial scan: the device was already on, so it must not raise a "connected" notification.
                initial |= r.LastPercent is null;
                r.LastPercent = b.Percent;
                reading = new BatteryReading(r.Id, r.Name, r.Kind, b.Percent, b.Charging, true, DeviceTransport.Receiver);
                break;
            case ReceiverRead.Disconnected:
                reading = new BatteryReading(r.Id, r.Name, r.Kind, r.LastPercent, null, false, DeviceTransport.Receiver);
                break;
            case ReceiverRead.Asleep:
                // Idle or off (the receiver cannot tell): the registry keeps the last state.
                reading = new BatteryReading(r.Id, r.Name, r.Kind, null, null, false, DeviceTransport.Receiver, Asleep: true);
                break;
            default:
                return;
        }

        post(() => ReadingChanged?.Invoke(reading, initial));
    }

    private sealed class Receiver(string path, string id, string name, DeviceKind kind)
    {
        public string Path { get; } = path;
        public string Id { get; } = id;
        public string Name { get; } = name;
        public DeviceKind Kind { get; } = kind;
        public SemaphoreSlim Busy { get; } = new(1, 1);
        public int? LastPercent { get; set; }
    }
}
