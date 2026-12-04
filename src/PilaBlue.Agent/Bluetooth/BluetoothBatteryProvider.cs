using PilaBlue.Core.Devices;
using Windows.Devices.Enumeration;

namespace PilaBlue.Agent.Bluetooth;

/// <summary>
/// Reads battery levels of Bluetooth devices from the PnP property Windows shows in
/// Settings. Event driven: a single DeviceWatcher.
/// Readings are raised on the UI thread through <paramref name="post"/>.
/// </summary>
internal sealed class BluetoothBatteryProvider(Action<Action> post) : IBatteryProvider
{
    // LE and classic Bluetooth device nodes (one per physical device).
    private const string Selector = """System.Devices.DeviceInstanceId:~<"BTHLE\Dev_" OR System.Devices.DeviceInstanceId:~<"BTHENUM\Dev_" """;
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    private const string ConnectedKey = "{83DA6326-97A6-4088-9453-A1923F573B29} 15"; // DEVPKEY_Device_IsConnected
    private const string NameKey = "System.ItemNameDisplay";
    private const string ContainerKey = "System.Devices.ContainerId";
    private const string CategoryKey = "System.Devices.Aep.Category";

    private static readonly WinRTStringList Properties = new(BatteryKey, ConnectedKey, NameKey, ContainerKey);
    private const string AepContainerKey = "System.Devices.Aep.ContainerId";
    private static readonly WinRTStringList CategoryProperties = new(CategoryKey, AepContainerKey);
    private static readonly string[] PairedSelectors =
    [
        Windows.Devices.Bluetooth.BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),
        Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromPairingState(true),
    ];

    private readonly Lock gate = new();
    private readonly Dictionary<string, Known> known = new(StringComparer.Ordinal);
    private DeviceWatcher? watcher;
    private bool enumerationCompleted;
    private bool disposed;

    public event Action<BatteryReading, bool>? ReadingChanged;

    public void Start()
    {
        var w = DeviceInformation.CreateWatcher(Selector, Properties, DeviceInformationKind.Device);
        w.Added += (_, info) => Merge(info.Id, info.Name, info.Properties);
        w.Updated += (_, update) => Merge(update.Id, null, update.Properties);
        w.Removed += (_, update) => Remove(update.Id);
        w.EnumerationCompleted += (_, _) => { lock (gate) enumerationCompleted = true; };
        w.Stopped += (_, _) => Log.Info("Bluetooth", $"watcher stopped: {w.Status}");
        watcher = w;
        w.Start();
    }

    public void RefreshAll()
    {
        RestartIfStopped();
        string[] ids;
        lock (gate) ids = [.. known.Keys];
        foreach (var id in ids) _ = RefreshAsync(id);
    }

    /// <summary>
    /// A watcher stops or aborts when the Bluetooth service restarts; recreate it on the next refresh
    /// (not from its Stopped event, which would spin while the service is down).
    /// </summary>
    private void RestartIfStopped()
    {
        if (disposed || watcher is null or { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted }) return;
        try
        {
            Log.Info("Bluetooth", $"restarting watcher ({watcher.Status})");
            Start();
        }
        catch (Exception ex)
        {
            Log.Error("Bluetooth.Restart", ex);
        }
    }

    /// <summary>The device was unpaired or removed: report it as disconnected and forget it.</summary>
    private void Remove(string id)
    {
        if (disposed) return;
        BatteryReading reading;
        lock (gate)
        {
            if (!known.Remove(id, out var k)) return;
            reading = new BatteryReading(id, k.Name, k.Kind, k.Percent, null, false);
        }

        post(() => ReadingChanged?.Invoke(reading, false));
    }

    private async Task RefreshAsync(string id)
    {
        try
        {
            var info = await DeviceInformation.CreateFromIdAsync(id, Properties, DeviceInformationKind.Device);
            Merge(info.Id, info.Name, info.Properties);
        }
        catch (Exception ex)
        {
            // Fire-and-forget: a device that cannot be read is skipped until the next refresh.
            Log.Error("Bluetooth.Refresh", ex);
        }
    }

    private void Merge(string id, string? name, IReadOnlyDictionary<string, object> props)
    {
        if (disposed) return;
        BatteryReading reading;
        bool initial;
        string? containerToResolve = null;
        lock (gate)
        {
            if (!known.TryGetValue(id, out var k)) known[id] = k = new Known();
            if (!string.IsNullOrEmpty(name)) k.Name = name;
            if (props.TryGetValue(NameKey, out var n) && n is string ns && ns.Length > 0) k.Name = ns;
            if (props.TryGetValue(BatteryKey, out var b)) k.Percent = b is byte pb ? pb : null;
            if (props.TryGetValue(ConnectedKey, out var c) && c is bool cb) k.Connected = cb;
            if (props.TryGetValue(ContainerKey, out var ct) && ct is Guid g && k.Container is null)
            {
                k.Container = g;
                containerToResolve = g.ToString("B");
            }

            initial = !enumerationCompleted;
            reading = new BatteryReading(id, k.Name, k.Kind, k.Percent, null, k.Connected);
        }

        post(() => ReadingChanged?.Invoke(reading, initial));
        if (containerToResolve is not null) _ = ResolveKindAsync(id, containerToResolve);
    }

    /// <summary>Looks up the device category once to choose its glyph.</summary>
    private async Task ResolveKindAsync(string id, string containerId)
    {
        try
        {
            // The category lives on the paired Bluetooth association endpoint of the same container.
            // (An unrestricted association-endpoint query also scans the network and can hang.)
            var categories = new List<string>();
            foreach (var selector in PairedSelectors)
            {
                var endpoints = await DeviceInformation.FindAllAsync(selector, CategoryProperties, DeviceInformationKind.AssociationEndpoint);
                foreach (var e in endpoints)
                {
                    if (e.Properties.TryGetValue(AepContainerKey, out var c) && c is Guid g && g.ToString("B") == containerId
                        && e.Properties.TryGetValue(CategoryKey, out var v) && AsStringArray(v) is { } a)
                    {
                        categories.AddRange(a);
                    }
                }
            }
            var kind = KindFromCategories(categories);
            Log.Info("Bluetooth", $"device kind {kind} from [{string.Join(", ", categories)}]");
            if (kind == DeviceKind.Generic) return;

            BatteryReading reading;
            lock (gate)
            {
                if (!known.TryGetValue(id, out var k)) return;
                k.Kind = kind;
                reading = new BatteryReading(id, k.Name, k.Kind, k.Percent, null, k.Connected);
            }

            post(() => ReadingChanged?.Invoke(reading, false));
        }
        catch (Exception ex)
        {
            // Fire-and-forget: never let a lookup failure escape; the glyph just stays generic.
            Log.Error("Bluetooth.Category", ex);
        }
    }

    /// <summary>
    /// Reads a string-array property value. In the agent's AOT configuration CsWinRT does not
    /// unbox WinRT arrays: they arrive as a raw IInspectable wrapping IPropertyValue, not string[].
    /// </summary>
    internal static string[]? AsStringArray(object? value) => value switch
    {
        string[] a => a,
        WinRT.IInspectable boxed => PropertyValueStrings(boxed),
        _ => null,
    };

    private static readonly Guid IidPropertyValue = new("4BD682DD-7554-40E9-9A9B-82654EDE7E62");
    private const int PropertyTypeStringArray = 1036;
    private const int SlotGetType = 6;          // IPropertyValue::get_Type (after the 6 IInspectable slots)
    private const int SlotGetStringArray = 37;  // IPropertyValue::GetStringArray

    private static unsafe string[]? PropertyValueStrings(WinRT.IInspectable boxed)
    {
        if (boxed.ObjRef.TryAs(IidPropertyValue, out IntPtr pv) < 0) return null;
        try
        {
            var vtbl = *(void***)pv;
            int type;
            if (((delegate* unmanaged[Stdcall]<IntPtr, int*, int>)vtbl[SlotGetType])(pv, &type) < 0 || type != PropertyTypeStringArray)
                return null;

            uint length;
            IntPtr* items;
            if (((delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr**, int>)vtbl[SlotGetStringArray])(pv, &length, &items) < 0)
                return null;

            var result = new string[length];
            for (var i = 0; i < length; i++)
            {
                result[i] = WinRT.MarshalString.FromAbi(items[i]);
                WinRT.MarshalString.DisposeAbi(items[i]);
            }

            System.Runtime.InteropServices.Marshal.FreeCoTaskMem((IntPtr)items);
            return result;
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.Release(pv);
        }
    }

    internal static DeviceKind KindFromCategories(IEnumerable<string>? categories)
    {
        foreach (var c in categories ?? [])
        {
            if (c.Contains("Mouse", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Mouse;
            if (c.Contains("Keyboard", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Keyboard;
            if (c.Contains("Speaker", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Speaker;
            if (c.Contains("Phone", StringComparison.OrdinalIgnoreCase) && !c.Contains("Headphone", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Phone;
            if (c.Contains("Gaming", StringComparison.OrdinalIgnoreCase) || c.Contains("Gamepad", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Gamepad;
            if (c.Contains("Audio", StringComparison.OrdinalIgnoreCase) || c.Contains("Headset", StringComparison.OrdinalIgnoreCase) || c.Contains("Headphone", StringComparison.OrdinalIgnoreCase)) return DeviceKind.Headset;
        }

        return DeviceKind.Generic;
    }

    public void Dispose()
    {
        disposed = true;
        if (watcher is { Status: DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted }) watcher.Stop();
    }

    private sealed class Known
    {
        public string Name { get; set; } = "";
        public int? Percent { get; set; }
        public bool Connected { get; set; }
        public Guid? Container { get; set; }
        public DeviceKind Kind { get; set; }
    }
}
