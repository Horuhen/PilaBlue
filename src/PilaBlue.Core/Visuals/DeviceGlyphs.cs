using PilaBlue.Core.Devices;

namespace PilaBlue.Core.Visuals;

/// <summary>Segoe Fluent Icons glyph and display-name key for each device kind.</summary>
public static class DeviceGlyphs
{
    public static string For(DeviceKind kind) => kind switch
    {
        DeviceKind.Mouse => "",
        DeviceKind.Keyboard => "",
        DeviceKind.Headset => "",
        DeviceKind.Gamepad => "",
        DeviceKind.Speaker => "",
        DeviceKind.Phone => "",
        DeviceKind.Pen => "",
        _ => "",
    };

    public static string NameKey(DeviceKind kind) => $"Kind.{kind}";
}
