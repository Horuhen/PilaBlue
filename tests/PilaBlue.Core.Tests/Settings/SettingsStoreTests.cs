using PilaBlue.Core.Settings;

namespace PilaBlue.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempDir dir = new();

    public void Dispose() => dir.Dispose();

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
        => Assert.Equivalent(new AppSettings(), SettingsStore.Load(dir.File("missing.json")));

    [Fact]
    public void Load_CorruptJson_ReturnsDefaults()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, "{ not json");
        Assert.Equivalent(new AppSettings(), SettingsStore.Load(path));
    }

    [Fact]
    public void TryReload_LockedFile_ReportsFailure()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, """{ "ReadIntervalMinutes": 9 }""");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(SettingsStore.TryReload(path, out _));
    }

    [Fact]
    public void TryReload_ReadableFile_ReturnsIt()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, """{ "ReadIntervalMinutes": 9 }""");
        Assert.True(SettingsStore.TryReload(path, out var s));
        Assert.Equal(9, s.ReadIntervalMinutes);
    }

    [Fact]
    public void TryReload_MissingOrCorrupt_ReturnsDefaults()
    {
        Assert.True(SettingsStore.TryReload(dir.File("missing.json"), out var missing));
        Assert.Equivalent(new AppSettings(), missing);
        var path = dir.File("settings.json");
        File.WriteAllText(path, "{ not json");
        Assert.True(SettingsStore.TryReload(path, out var corrupt));
        Assert.Equivalent(new AppSettings(), corrupt);
    }

    [Fact]
    public void Load_SettingsWithoutSeparatedDevices_IsEmpty()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, """{ "SchemaVersion": 1, "Language": "es-419" }""");
        Assert.Empty(SettingsStore.Load(path).SeparatedDevices);
    }

    [Fact]
    public void Load_EmptyFile_ReturnsDefaults()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, "");
        Assert.Equivalent(new AppSettings(), SettingsStore.Load(path));
    }

    [Fact]
    public void Load_FileWithUtf8Bom_IsRead()
    {
        // Windows PowerShell 5 and some editors write a byte-order mark.
        var path = dir.File("settings.json");
        File.WriteAllText(path, """{"IconStyle":"IconOnly"}""", new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        Assert.Equal(IconStyle.IconOnly, SettingsStore.Load(path).IconStyle);
    }

    [Fact]
    public void Load_FileLargerThan256KB_ReturnsDefaults()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, "{\"Language\":\"es-419\",\"Pad\":\"" + new string('x', 300 * 1024) + "\"}");
        Assert.Equivalent(new AppSettings(), SettingsStore.Load(path));
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var path = dir.File("settings.json");
        var s = new AppSettings { IconStyle = IconStyle.IconOnly, Language = "es-419" };
        s.Widget.Position = WidgetPosition.Left;
        s.Notifications.PerDevice["dev1"] = new DeviceMute { LowBattery = true };

        SettingsStore.Save(path, s);
        var loaded = SettingsStore.Load(path);

        Assert.Equal(IconStyle.IconOnly, loaded.IconStyle);
        Assert.Equal("es-419", loaded.Language);
        Assert.Equal(WidgetPosition.Left, loaded.Widget.Position);
        Assert.True(loaded.Notifications.PerDevice["dev1"].LowBattery);
        Assert.False(loaded.Notifications.PerDevice["dev1"].Connected);
    }

    [Fact]
    public void Save_LeavesNoTempFileBehind()
    {
        var path = dir.File("settings.json");
        SettingsStore.Save(path, new AppSettings());
        Assert.Equal(["settings.json"], Directory.GetFiles(dir.Path).Select(Path.GetFileName));
    }

    [Fact]
    public void Normalize_UnknownEnumValue_UsesDefault()
    {
        var path = dir.File("settings.json");
        File.WriteAllText(path, """{"IconStyle":"Sparkles","Widget":{"Position":"Top"},"Language":"es-419"}""");
        var loaded = SettingsStore.Load(path);
        Assert.Equal(IconStyle.BatteryWithPercent, loaded.IconStyle);
        Assert.Equal(WidgetPosition.Right, loaded.Widget.Position);
        Assert.Equal("es-419", loaded.Language);
    }
}
