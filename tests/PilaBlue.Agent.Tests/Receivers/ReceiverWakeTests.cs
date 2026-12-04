using PilaBlue.Agent.Receivers;
using PilaBlue.Core.Devices;

namespace PilaBlue.Agent.Tests.Receivers;

public class ReceiverWakeTests
{
    private static readonly SupportedReceiver[] Models = [new(0x373E, 0x0047, DeviceKind.Mouse)];

    [Theory]
    [InlineData(@"\\?\HID#VID_373E&PID_0047&MI_00#b&7c00d56&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}", true)]
    [InlineData(@"\\?\hid#vid_373e&pid_0047&mi_00#b&7c00d56&0&0000#{378de44c-56ef-11d1-bc8c-00a0c91405dd}", true)]
    [InlineData(@"\\?\HID#VID_373E&PID_0046&MI_00#x#{378de44c-56ef-11d1-bc8c-00a0c91405dd}", false)]
    [InlineData(@"\\?\HID#{00001124-0000-1000-8000-00805f9b34fb}_VID&0002373e_PID&0047#x#{378de44c-56ef-11d1-bc8c-00a0c91405dd}", false)]
    [InlineData("", false)]
    public void IsReceiverInput_MatchesTheReceiversUsbInterfaceOnly(string deviceName, bool expected)
        => Assert.Equal(expected, ReceiverWake.IsReceiverInput(deviceName, Models));
}
