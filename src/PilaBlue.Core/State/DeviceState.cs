using System.Text.Json.Serialization;
using PilaBlue.Core.Devices;
using PilaBlue.Core.Settings;

namespace PilaBlue.Core.State;

/// <summary>Known devices, persisted by the agent as <c>state.json</c> and read by the panel.</summary>
public sealed class DeviceState
{
    public List<DeviceStateEntry> Devices { get; set; } = [];
}

public sealed record DeviceStateEntry(
    string DeviceId,
    string Name,
    [property: JsonConverter(typeof(TolerantEnumConverter<DeviceKind>))] DeviceKind Kind,
    int? LastPercent,
    bool IsConnected,
    [property: JsonConverter(typeof(TolerantEnumConverter<DeviceTransport>))] DeviceTransport Transport = DeviceTransport.Bluetooth,
    string? GroupId = null,
    string? MergeCandidate = null);
