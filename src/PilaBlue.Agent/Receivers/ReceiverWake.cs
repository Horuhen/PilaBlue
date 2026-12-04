using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;

namespace PilaBlue.Agent.Receivers;

/// <summary>
/// Notices when a sleeping receiver mouse moves again. A receiver cannot tell "asleep" from "off"
/// and says nothing when its mouse wakes, so while a receiver's device is not visible the agent listens
/// to raw mouse input and, on the first movement from that receiver, stops listening and re-reads it.
/// Not listening otherwise keeps the cost of mouse movement at zero.
/// </summary>
internal sealed unsafe class ReceiverWake(HWND window, IReadOnlyList<SupportedReceiver> models)
{
    private const ushort GenericDesktopPage = 0x01, MouseUsage = 0x02;

    private readonly Dictionary<nint, bool> fromReceiver = [];
    private bool listening;

    /// <summary>Raised on the UI thread on the first movement from a watched receiver.</summary>
    public event Action? Woke;

    /// <summary>True when a raw-input device name belongs to a supported receiver's USB interface.</summary>
    public static bool IsReceiverInput(string deviceName, IReadOnlyList<SupportedReceiver> models)
    {
        ArgumentNullException.ThrowIfNull(deviceName);
        ArgumentNullException.ThrowIfNull(models);
        return models.Any(m => deviceName.Contains($"VID_{m.VendorId:X4}&PID_{m.ProductId:X4}", StringComparison.OrdinalIgnoreCase));
    }

    public void SetListening(bool on)
    {
        if (on == listening) return;
        var device = new RAWINPUTDEVICE
        {
            usUsagePage = GenericDesktopPage,
            usUsage = MouseUsage,
            dwFlags = on ? RAWINPUTDEVICE_FLAGS.RIDEV_INPUTSINK : RAWINPUTDEVICE_FLAGS.RIDEV_REMOVE,
            hwndTarget = on ? window : HWND.Null,
        };
        if (PInvoke.RegisterRawInputDevices(&device, 1, (uint)sizeof(RAWINPUTDEVICE)))
        {
            listening = on;
            Log.Info("Receiver", on ? "listening for receiver mouse movement" : "stopped listening for mouse movement");
        }
    }

    /// <summary>Call for every WM_INPUT the agent's window receives.</summary>
    public void OnRawInput(LPARAM lParam)
    {
        if (!listening) return;
        RAWINPUTHEADER header;
        uint size = (uint)sizeof(RAWINPUTHEADER);
        if (PInvoke.GetRawInputData(new HRAWINPUT(lParam.Value), RAW_INPUT_DATA_COMMAND_FLAGS.RID_HEADER, &header, &size, (uint)sizeof(RAWINPUTHEADER)) == unchecked((uint)-1))
            return;

        nint handle = (nint)header.hDevice.Value;
        if (!fromReceiver.TryGetValue(handle, out bool match))
            fromReceiver[handle] = match = IsReceiverInput(DeviceName(header.hDevice), models);
        if (!match) return;

        SetListening(false);
        Woke?.Invoke();
    }

    private static string DeviceName(HANDLE device)
    {
        uint chars = 0;
        PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, null, &chars);
        if (chars == 0 || chars > 1024) return "";
        var buffer = stackalloc char[(int)chars];
        uint got = PInvoke.GetRawInputDeviceInfo(device, RAW_INPUT_DEVICE_INFO_COMMAND.RIDI_DEVICENAME, buffer, &chars);
        return got == unchecked((uint)-1) ? "" : new string(buffer);
    }
}
