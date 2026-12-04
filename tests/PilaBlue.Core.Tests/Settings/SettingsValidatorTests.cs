using PilaBlue.Core.Devices;
using PilaBlue.Core.Settings;

namespace PilaBlue.Core.Tests.Settings;

public class SettingsValidatorTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-5, 1)]
    [InlineData(99, 30)]
    [InlineData(7, 7)]
    public void Normalize_ClampsInterval(int input, int expected)
        => Assert.Equal(expected, SettingsValidator.Normalize(new AppSettings { ReadIntervalMinutes = input }).ReadIntervalMinutes);

    [Fact]
    public void Normalize_ThresholdsOutOfRange()
    {
        var n = SettingsValidator.Normalize(new AppSettings { LowThreshold = 0, HighThreshold = 150 });
        Assert.Equal(1, n.LowThreshold);
        Assert.Equal(99, n.HighThreshold);
    }

    [Fact]
    public void Normalize_HighNotAboveLow_ResetsBoth()
    {
        var n = SettingsValidator.Normalize(new AppSettings { HighThreshold = 20, LowThreshold = 40 });
        Assert.Equal(50, n.HighThreshold);
        Assert.Equal(20, n.LowThreshold);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#GGGGGG")]
    [InlineData(null)]
    public void Normalize_InvalidColor_UsesDefault(string? bad)
    {
        var s = new AppSettings();
        s.Colors.Low = bad!;
        Assert.Equal(new ColorSettings().Low, SettingsValidator.Normalize(s).Colors.Low);
    }

    [Fact]
    public void Normalize_ValidColor_IsKept()
    {
        var s = new AppSettings();
        s.Colors.High = "#00ff00";
        Assert.Equal("#00ff00", SettingsValidator.Normalize(s).Colors.High);
    }

    [Theory]
    [InlineData("xx-YY", "system")]
    [InlineData("", "system")]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("system", "system")]
    public void Normalize_Language(string input, string expected)
        => Assert.Equal(expected, SettingsValidator.Normalize(new AppSettings { Language = input }).Language);

    [Fact]
    public void Normalize_MonitorIdTooLong_BecomesPrimary()
    {
        var s = new AppSettings();
        s.Widget.MonitorId = new string('m', 513);
        Assert.Equal("", SettingsValidator.Normalize(s).Widget.MonitorId);
    }

    [Fact]
    public void Normalize_NullSections_BecomeDefaults()
    {
        var s = new AppSettings { Colors = null!, Widget = null!, Notifications = null! };
        var n = SettingsValidator.Normalize(s);
        Assert.Equivalent(new ColorSettings(), n.Colors);
        Assert.Equivalent(new WidgetSettings(), n.Widget);
        Assert.Equivalent(new NotificationSettings(), n.Notifications);
    }

    [Fact]
    public void Normalize_TooManyPerDeviceEntries_TruncatesTo256()
    {
        var s = new AppSettings();
        for (int i = 0; i < 300; i++) s.Notifications.PerDevice[$"dev{i}"] = new DeviceMute();
        Assert.Equal(256, SettingsValidator.Normalize(s).Notifications.PerDevice.Count);
    }

    [Fact]
    public void Normalize_DeviceIcons_KeepsValidAndDropsInvalid()
    {
        var s = new AppSettings();
        s.DeviceIcons["mouse"] = "Speaker";
        s.DeviceIcons["bad"] = "Toaster";
        s.DeviceIcons[""] = "Mouse";
        s.DeviceIcons[new string('d', 513)] = "Mouse";
        var icons = SettingsValidator.Normalize(s).DeviceIcons;
        Assert.Equal(["mouse"], icons.Keys);
        Assert.Equal("Speaker", icons["mouse"]);
    }

    [Fact]
    public void Normalize_NullDeviceIcons_BecomesEmpty()
        => Assert.Empty(SettingsValidator.Normalize(new AppSettings { DeviceIcons = null! }).DeviceIcons);

    [Fact]
    public void Normalize_TooManyDeviceIcons_TruncatesTo256()
    {
        var s = new AppSettings();
        for (int i = 0; i < 300; i++) s.DeviceIcons[$"dev{i}"] = "Mouse";
        Assert.Equal(256, SettingsValidator.Normalize(s).DeviceIcons.Count);
    }

    [Fact]
    public void Normalize_SeparatedDevices_DropsInvalidAndDuplicates()
    {
        var s = new AppSettings { SeparatedDevices = ["rx1", "", "rx1", new string('d', 513), "rx2"] };
        Assert.Equal(["rx1", "rx2"], SettingsValidator.Normalize(s).SeparatedDevices);
    }

    [Fact]
    public void Normalize_NullSeparatedDevices_BecomesEmpty()
        => Assert.Empty(SettingsValidator.Normalize(new AppSettings { SeparatedDevices = null! }).SeparatedDevices);

    [Fact]
    public void Normalize_TooManySeparatedDevices_TruncatesTo256()
    {
        var s = new AppSettings();
        for (int i = 0; i < 300; i++) s.SeparatedDevices.Add($"dev{i}");
        Assert.Equal(256, SettingsValidator.Normalize(s).SeparatedDevices.Count);
    }

    [Fact]
    public void IconFor_OverrideWins_OtherwiseDetected()
    {
        var s = new AppSettings();
        s.DeviceIcons["a"] = "Speaker";
        Assert.Equal(DeviceKind.Speaker, s.IconFor("a", DeviceKind.Headset));
        Assert.Equal(DeviceKind.Headset, s.IconFor("b", DeviceKind.Headset));
    }

    [Fact]
    public void Normalize_DoesNotMutateInput()
    {
        var s = new AppSettings { ReadIntervalMinutes = 0 };
        SettingsValidator.Normalize(s);
        Assert.Equal(0, s.ReadIntervalMinutes);
    }
}
