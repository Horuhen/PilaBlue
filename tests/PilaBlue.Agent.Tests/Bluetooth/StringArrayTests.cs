using PilaBlue.Agent.Bluetooth;
using Windows.Foundation;

namespace PilaBlue.Agent.Tests.Bluetooth;

public class StringArrayTests
{
    private static readonly string[] Categories = ["Input.Mouse", "Input.Keyboard"];

    [Fact]
    public void ManagedArray_IsReturned()
        => Assert.Equal(Categories, BluetoothBatteryProvider.AsStringArray(Categories)!);

    // In the agent's AOT configuration WinRT hands over a boxed IPropertyValue instead of string[].
    [Fact]
    public void BoxedPropertyValue_IsUnwrapped()
        => Assert.Equal(Categories, BluetoothBatteryProvider.AsStringArray(PropertyValue.CreateStringArray(Categories))!);

    [Fact]
    public void OtherValues_AreNull()
    {
        Assert.Null(BluetoothBatteryProvider.AsStringArray(null));
        Assert.Null(BluetoothBatteryProvider.AsStringArray(PropertyValue.CreateInt32(5)));
    }
}
