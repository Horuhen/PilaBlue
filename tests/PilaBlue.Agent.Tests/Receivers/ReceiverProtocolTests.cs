using PilaBlue.Agent.Receivers;

namespace PilaBlue.Agent.Tests.Receivers;

public class ReceiverProtocolTests
{
    /// <summary>Win32 feature buffer (byte 0 = report id 0) whose payload starts with <paramref name="payload"/>.</summary>
    private static byte[] Reply(params byte[] payload)
    {
        var b = new byte[ReceiverProtocol.ReportLength];
        payload.CopyTo(b, 1);
        return b;
    }

    private static readonly byte[] Observed = Reply(0xA1, 0x00, 0x02, 0x02, 0x00, 0x83, 0x00, 0x26);
    private static readonly byte[] NotReady = Reply(0xA0, 0x00, 0x02, 0x02, 0x00, 0x83);

    [Fact]
    public void BatteryQuery_MatchesObservedCommand()
    {
        var q = ReceiverProtocol.BatteryQuery();
        Assert.Equal(65, q.Length);
        Assert.Equal(0x02, q[3]);
        Assert.Equal(0x02, q[4]);
        Assert.Equal(0x83, q[6]);
        Assert.Equal(3, q.Count(b => b != 0));
    }

    [Fact]
    public void Decode_ObservedReply()
        => Assert.Equal(new Reply(ReplyStatus.Battery, 38, false), ReceiverProtocol.Decode(Observed));

    [Fact]
    public void Decode_ShiftedReply()
        => Assert.Equal(new Reply(ReplyStatus.Battery, 100, true), ReceiverProtocol.Decode(Reply(0x00, 0xA1, 0x00, 0x02, 0x02, 0x00, 0x83, 0x01, 0x64)));

    [Fact]
    public void Decode_A0_IsNotReady()
        => Assert.Equal(ReplyStatus.NotReady, ReceiverProtocol.Decode(NotReady).Status);

    [Fact]
    public void Decode_AboveA1_IsResend()
        => Assert.Equal(ReplyStatus.Resend, ReceiverProtocol.Decode(Reply(0xA2)).Status);

    [Fact]
    public void Decode_OtherCommand_IsForeign()
        => Assert.Equal(ReplyStatus.Foreign, ReceiverProtocol.Decode(Reply(0xA1, 0x00, 0x02, 0x02, 0x00, 0x05, 0x00, 0x26)).Status);

    [Fact]
    public void Decode_WrongLength_IsForeign()
        => Assert.Equal(ReplyStatus.Foreign, ReceiverProtocol.Decode(Observed.AsSpan(0, 20)).Status);

    [Fact]
    public void Decode_PercentAbove100_IsClamped()
        => Assert.Equal(100, ReceiverProtocol.Decode(Reply(0xA1, 0x00, 0x02, 0x02, 0x00, 0x83, 0x00, 0xFA)).Percent);

    [Fact]
    public void ReadBattery_NotReadyThenBattery_ReturnsBattery()
    {
        var ch = new FakeChannel(NotReady, NotReady, Observed);
        Assert.Equal(new ReceiverRead.Battery(38, false), ReceiverProtocol.ReadBattery(ch, _ => { }));
        Assert.Equal(1, ch.Sets);
        Assert.Equal(3, ch.Gets);
    }

    // Verified on hardware: the receiver keeps answering 0xA0 while the mouse sleeps (or is off).
    [Fact]
    public void ReadBattery_AlwaysNotReady_ReturnsAsleepAfter31Reads()
    {
        var ch = new FakeChannel(NotReady) { RepeatLast = true };
        Assert.IsType<ReceiverRead.Asleep>(ReceiverProtocol.ReadBattery(ch, _ => { }));
        Assert.Equal(31, ch.Gets);
    }

    [Fact]
    public void ReadBattery_ChannelFails_ReturnsDisconnected()
    {
        var ch = new FakeChannel(Observed) { FailGet = true };
        Assert.IsType<ReceiverRead.Disconnected>(ReceiverProtocol.ReadBattery(ch, _ => { }));
    }

    [Fact]
    public void ReadBattery_ForeignReply_ReturnsUnchanged()
    {
        var ch = new FakeChannel(Reply(0xA1, 0x00, 0x02, 0x02, 0x00, 0x05));
        Assert.IsType<ReceiverRead.Unchanged>(ReceiverProtocol.ReadBattery(ch, _ => { }));
    }

    [Fact]
    public void ReadBattery_ResendThenBattery_ResendsQuery()
    {
        var ch = new FakeChannel(Reply(0xA2), Observed);
        Assert.Equal(new ReceiverRead.Battery(38, false), ReceiverProtocol.ReadBattery(ch, _ => { }));
        Assert.Equal(2, ch.Sets);
    }

    private sealed class FakeChannel(params byte[][] replies) : IFeatureChannel
    {
        private int next;

        public bool RepeatLast { get; init; }
        public bool FailGet { get; init; }
        public int Sets { get; private set; }
        public int Gets { get; private set; }

        public bool TrySetFeature(byte[] buffer)
        {
            Sets++;
            return true;
        }

        public bool TryGetFeature(byte[] buffer)
        {
            Gets++;
            if (FailGet) return false;
            var r = replies[Math.Min(next, replies.Length - 1)];
            if (next < replies.Length - 1 || !RepeatLast) next++;
            r.CopyTo(buffer, 0);
            return true;
        }
    }
}
