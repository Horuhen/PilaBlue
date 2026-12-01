using PilaBlue.Core.Notifications;
using PilaBlue.Core.Settings;

namespace PilaBlue.Core.Tests.Devices;

public class NotificationPolicyTests
{
    [Theory]
    [InlineData(NotificationKind.Connected)]
    [InlineData(NotificationKind.Disconnected)]
    [InlineData(NotificationKind.LowBattery)]
    public void Defaults_AllowEverything(NotificationKind kind)
        => Assert.True(NotificationPolicy.Allows(new NotificationSettings(), "dev1", kind));

    [Theory]
    [InlineData(NotificationKind.Connected)]
    [InlineData(NotificationKind.Disconnected)]
    [InlineData(NotificationKind.LowBattery)]
    public void Policy_MuteAllBlocksEverything(NotificationKind kind)
        => Assert.False(NotificationPolicy.Allows(new NotificationSettings { MuteAll = true }, "dev1", kind));

    [Fact]
    public void Policy_GlobalTypeOff_Blocks()
    {
        var n = new NotificationSettings { Disconnected = false };
        Assert.False(NotificationPolicy.Allows(n, "dev1", NotificationKind.Disconnected));
        Assert.True(NotificationPolicy.Allows(n, "dev1", NotificationKind.Connected));
    }

    [Fact]
    public void Policy_PerDeviceType_BlocksOnlyThatType()
    {
        var n = new NotificationSettings();
        n.PerDevice["dev1"] = new DeviceMute { LowBattery = true };
        Assert.False(NotificationPolicy.Allows(n, "dev1", NotificationKind.LowBattery));
        Assert.True(NotificationPolicy.Allows(n, "dev1", NotificationKind.Connected));
        Assert.True(NotificationPolicy.Allows(n, "dev2", NotificationKind.LowBattery));
    }
}
