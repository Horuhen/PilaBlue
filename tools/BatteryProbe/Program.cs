// BatteryProbe — diagnostic tool that lists Bluetooth devices and every
// battery/connection property Windows exposes for them.
//   dotnet run --project tools/BatteryProbe            one-shot dump
//   dotnet run --project tools/BatteryProbe -- --watch watch for changes
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;

const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
string[] props =
[
    BatteryKey,
    "System.Devices.Aep.IsConnected",
    "System.Devices.Connected",
    "System.Devices.ContainerId",
    "System.Devices.Aep.ProtocolId",
    "System.Devices.Aep.Category",
    "System.Devices.DeviceInstanceId",
    "{83DA6326-97A6-4088-9453-A1923F573B29} 15", // DEVPKEY_Device_IsConnected? (probe)
    "System.Devices.Present",
    "System.ItemNameDisplay",
];

bool watch = args.Contains("--watch");

if (!watch)
{
    foreach (var (kind, selector) in Selectors())
    {
        Console.WriteLine($"\n===== {kind} | {selector}");
        DeviceInformationCollection list;
        try { list = await DeviceInformation.FindAllAsync(selector, props, kind); }
        catch (Exception ex) { Console.WriteLine($"  ERROR {ex.Message}"); continue; }
        foreach (var d in list) Dump(d.Name, d.Id, d.Properties);
    }
    await ProbeGatt();
    return;
}

foreach (var (kind, selector) in Selectors())
{
    var w = DeviceInformation.CreateWatcher(selector, props, kind);
    string tag = kind.ToString();
    w.Added += (_, d) => { Stamp(tag, "ADDED"); Dump(d.Name, d.Id, d.Properties); };
    w.Updated += (_, u) => { Stamp(tag, "UPDATED"); Dump("", u.Id, u.Properties); };
    w.Removed += (_, u) => { Stamp(tag, "REMOVED"); Console.WriteLine($"  {u.Id}"); };
    w.EnumerationCompleted += (_, _) => Stamp(tag, "ENUMERATION COMPLETED");
    w.Start();
}
Console.WriteLine("Watching... press Enter to quit.");
Console.ReadLine();

static IEnumerable<(DeviceInformationKind, string)> Selectors()
{
    // PnP devices that carry the battery property (what Settings shows).
    yield return (DeviceInformationKind.Device,
        """System.Devices.DeviceInstanceId:~<"BTHLE\Dev_" OR System.Devices.DeviceInstanceId:~<"BTHENUM\Dev_" """);
    // Bluetooth classic + LE association endpoints (paired).
    yield return (DeviceInformationKind.AssociationEndpoint, BluetoothDevice.GetDeviceSelectorFromPairingState(true));
    yield return (DeviceInformationKind.AssociationEndpoint, BluetoothLEDevice.GetDeviceSelectorFromPairingState(true));
}

static void Stamp(string kind, string what) => Console.WriteLine($"\n[{DateTime.Now:HH:mm:ss}] {kind} {what}");

static void Dump(string name, string id, IReadOnlyDictionary<string, object> p)
{
    bool hasBattery = p.TryGetValue(BatteryKey, out var b) && b is not null;
    bool isBt = id.Contains("BTH", StringComparison.OrdinalIgnoreCase) || id.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase);
    if (!hasBattery && !isBt && name.Length > 0) return;
    Console.WriteLine($"  * {name}\n    id={id}");
    foreach (var kv in p) if (kv.Value is not null) Console.WriteLine($"    {kv.Key} = {kv.Value}");
}

static async Task ProbeGatt()
{
    Console.WriteLine("\n===== GATT Battery Service (0x180F) on paired LE devices");
    var les = await DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true));
    foreach (var d in les)
    {
        try
        {
            using var dev = await BluetoothLEDevice.FromIdAsync(d.Id);
            if (dev is null) { Console.WriteLine($"  {d.Name}: FromIdAsync null"); continue; }
            var svc = await dev.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Uncached);
            Console.WriteLine($"  {d.Name}: status={svc.Status} services={svc.Services.Count} conn={dev.ConnectionStatus}");
            foreach (var s in svc.Services)
            {
                var ch = await s.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel);
                Console.WriteLine($"    characteristics status={ch.Status} count={ch.Characteristics.Count}");
                foreach (var c in ch.Characteristics)
                {
                    var r = await c.ReadValueAsync(BluetoothCacheMode.Uncached);
                    if (r.Status == GattCommunicationStatus.Success)
                    {
                        var reader = Windows.Storage.Streams.DataReader.FromBuffer(r.Value);
                        Console.WriteLine($"    battery={reader.ReadByte()}% notify={c.CharacteristicProperties.HasFlag(GattCharacteristicProperties.Notify)}");
                    }
                    else Console.WriteLine($"    read status={r.Status}");
                }
                s.Dispose();
            }
        }
        catch (Exception ex) { Console.WriteLine($"  {d.Name}: ERROR {ex.GetType().Name} {ex.Message}"); }
    }
}
