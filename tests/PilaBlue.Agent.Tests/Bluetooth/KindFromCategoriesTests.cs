using PilaBlue.Agent.Bluetooth;
using PilaBlue.Core.Devices;

namespace PilaBlue.Agent.Tests.Bluetooth;

public class KindFromCategoriesTests
{
    [Theory]
    [InlineData("Input.Mouse", DeviceKind.Mouse)]
    [InlineData("Input.Keyboard", DeviceKind.Keyboard)]
    [InlineData("Input.Gaming", DeviceKind.Gamepad)]
    [InlineData("Audio.Headphone", DeviceKind.Headset)]
    [InlineData("Audio.Speakers", DeviceKind.Speaker)]
    [InlineData("Communication.Phone", DeviceKind.Phone)]
    [InlineData("Multimedia", DeviceKind.Generic)]
    public void MapsCategory(string category, DeviceKind expected)
        => Assert.Equal(expected, BluetoothBatteryProvider.KindFromCategories([category]));

    [Fact]
    public void NoCategories_IsGeneric()
        => Assert.Equal(DeviceKind.Generic, BluetoothBatteryProvider.KindFromCategories(null));
}
