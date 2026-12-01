using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Devices.HumanInterfaceDevice;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace PilaBlue.Agent.Receivers;

/// <summary>Feature reports on one HID collection through Win32 (works from a full-trust process without admin rights).</summary>
internal sealed class HidFeatureChannel : IFeatureChannel, IDisposable
{
    private const uint GenericReadWrite = 0xC0000000; // GENERIC_READ | GENERIC_WRITE

    private readonly SafeFileHandle handle;

    private HidFeatureChannel(SafeFileHandle handle) => this.handle = handle;

    /// <summary>Opens the collection, or returns <c>null</c> when it cannot be opened (unplugged, in use, denied).</summary>
    public static HidFeatureChannel? Open(string path)
    {
        var h = PInvoke.CreateFile(
            path,
            GenericReadWrite,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);
        if (!h.IsInvalid) return new HidFeatureChannel(h);
        h.Dispose();
        return null;
    }

    /// <summary>True for the collection that carries the 64-byte feature report used by the battery query.</summary>
    public static bool IsBatteryCollection(string path)
    {
        using var channel = Open(path);
        return channel is not null && channel.FeatureReportLength() == ReceiverProtocol.ReportLength;
    }

    public unsafe bool TrySetFeature(byte[] buffer)
    {
        fixed (byte* p = buffer) return PInvoke.HidD_SetFeature(Raw, p, (uint)buffer.Length);
    }

    public unsafe bool TryGetFeature(byte[] buffer)
    {
        fixed (byte* p = buffer) return PInvoke.HidD_GetFeature(Raw, p, (uint)buffer.Length);
    }

    public void Dispose() => handle.Dispose();

    private HANDLE Raw => (HANDLE)handle.DangerousGetHandle();

    private int FeatureReportLength()
    {
        if (!PInvoke.HidD_GetPreparsedData(handle, out var data)) return 0;
        using (data)
        {
            return PInvoke.HidP_GetCaps((PHIDP_PREPARSED_DATA)data.DangerousGetHandle(), out var caps).SeverityCode == NTSTATUS.Severity.Success ? caps.FeatureReportByteLength : 0;
        }
    }
}
