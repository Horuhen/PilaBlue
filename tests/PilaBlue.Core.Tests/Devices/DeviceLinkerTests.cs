using PilaBlue.Core.Devices;

namespace PilaBlue.Core.Tests.Devices;

public class DeviceLinkerTests
{
    private static readonly string[] None = [];

    private static LinkCandidate Bt(string id, string name) => new(id, name, DeviceTransport.Bluetooth);

    private static LinkCandidate Rx(string id, string name) => new(id, name, DeviceTransport.Receiver);

    [Theory]
    [InlineData("Sample Mouse", "sample mouse")]
    [InlineData("  Sample Mouse  2.4G ", "sample mouse")]
    [InlineData("Sample Mouse 2.4GHz", "sample mouse")]
    [InlineData("Sample Mouse Receiver", "sample mouse")]
    [InlineData("Sample Mouse USB Dongle", "sample mouse")]
    [InlineData("Sample Mouse - Wireless", "sample mouse")]
    [InlineData("Wireless", "wireless")]
    public void Normalize_StripsSuffixesCaseAndSpaces(string name, string expected)
        => Assert.Equal(expected, DeviceLinker.Normalize(name));

    [Fact]
    public void Link_SameNormalizedName_Groups()
    {
        var r = DeviceLinker.Link([Bt("bt1", "Sample Mouse"), Rx("rx1", "Sample Mouse 2.4G")], None);
        Assert.Equal("bt1", r.GroupOf["rx1"]);
        Assert.Equal("bt1", r.GroupOf["bt1"]);
        Assert.Equal("bt1", r.Partner["rx1"]);
        Assert.Equal("rx1", r.Partner["bt1"]);
    }

    [Fact]
    public void Link_TwoBluetoothCandidates_DoesNotGroup()
    {
        var r = DeviceLinker.Link([Bt("bt1", "Sample Mouse"), Bt("bt2", "Sample Mouse"), Rx("rx1", "Sample Mouse 2.4G")], None);
        Assert.Empty(r.GroupOf);
        Assert.Empty(r.Partner);
    }

    [Fact]
    public void Link_SeparatedReceiver_NotGroupedButPartnerKept()
    {
        var r = DeviceLinker.Link([Bt("bt1", "Sample Mouse"), Rx("rx1", "Sample Mouse 2.4G")], ["rx1"]);
        Assert.Empty(r.GroupOf);
        Assert.Equal("bt1", r.Partner["rx1"]);
        Assert.Equal("rx1", r.Partner["bt1"]);
    }

    [Fact]
    public void Link_DifferentNames_DoesNotGroup()
    {
        var r = DeviceLinker.Link([Bt("bt1", "Sample Mouse"), Rx("rx1", "Keyboard 2.4G")], None);
        Assert.Empty(r.GroupOf);
        Assert.Empty(r.Partner);
    }

    [Fact]
    public void Link_TwoReceiversOrTwoBluetooth_NeverGroupSameTransport()
    {
        var r = DeviceLinker.Link([Rx("rx1", "Sample Mouse"), Rx("rx2", "Sample Mouse 2.4G")], None);
        Assert.Empty(r.GroupOf);
        Assert.Empty(r.Partner);
    }
}
