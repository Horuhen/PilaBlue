namespace PilaBlue.Agent.Receivers;

/// <summary>Feature-report access to one HID collection. Buffers are Win32 style: byte 0 is the report id (0).</summary>
internal interface IFeatureChannel
{
    bool TrySetFeature(byte[] buffer);

    bool TryGetFeature(byte[] buffer);
}

internal enum ReplyStatus
{
    Battery,
    NotReady,
    Resend,
    Foreign,
}

internal readonly record struct Reply(ReplyStatus Status, int Percent, bool Charging);

/// <summary>Outcome of one battery read through a receiver.</summary>
internal abstract record ReceiverRead
{
    private ReceiverRead()
    {
    }

    public sealed record Battery(int Percent, bool Charging) : ReceiverRead;

    /// <summary>The receiver cannot be reached (unplugged, I/O error).</summary>
    public sealed record Disconnected : ReceiverRead;

    /// <summary>The receiver answers but the device does not: it sleeps (idle) or is switched off.</summary>
    public sealed record Asleep : ReceiverRead;

    /// <summary>The reply belonged to something else; keep the last known reading.</summary>
    public sealed record Unchanged : ReceiverRead;
}

/// <summary>
/// Battery query for receivers with a 64-byte feature report: a fixed request, then a reply that starts
/// with 0xA1 and echoes the command byte 0x83. Lower first bytes mean "not ready yet", higher ones
/// ask for the request again. Only this query is ever sent.
/// </summary>
internal static class ReceiverProtocol
{
    public const int ReportLength = 65;
    private const byte ReplyOk = 0xA1;
    private const byte BatteryCommand = 0x83;
    private const int MaxNotReadyReads = 30;
    private const int MaxResends = 5;

    public static byte[] BatteryQuery()
    {
        var q = new byte[ReportLength];
        q[3] = 0x02;
        q[4] = 0x02;
        q[6] = BatteryCommand;
        return q;
    }

    public static Reply Decode(ReadOnlySpan<byte> buffer)
    {
        if (buffer.Length != ReportLength) return new Reply(ReplyStatus.Foreign, 0, false);
        if (buffer[1] == ReplyOk && buffer[4] == 0x02 && buffer[6] == BatteryCommand) return Battery(buffer[8], buffer[7]);
        if (buffer[2] == ReplyOk && buffer[5] == 0x02 && buffer[7] == BatteryCommand) return Battery(buffer[9], buffer[8]);
        return buffer[1] switch
        {
            < ReplyOk => new Reply(ReplyStatus.NotReady, 0, false),
            > ReplyOk => new Reply(ReplyStatus.Resend, 0, false),
            _ => new Reply(ReplyStatus.Foreign, 0, false),
        };
    }

    public static ReceiverRead ReadBattery(IFeatureChannel channel, Action<int> sleep)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(sleep);

        var reply = new byte[ReportLength];
        if (!channel.TrySetFeature(BatteryQuery())) return new ReceiverRead.Disconnected();
        sleep(100);
        if (!channel.TryGetFeature(reply)) return new ReceiverRead.Disconnected();

        int notReady = 0, resends = 0;
        while (true)
        {
            var r = Decode(reply);
            switch (r.Status)
            {
                case ReplyStatus.Battery:
                    return new ReceiverRead.Battery(r.Percent, r.Charging);
                case ReplyStatus.NotReady when notReady < MaxNotReadyReads:
                    notReady++;
                    break;
                case ReplyStatus.NotReady:
                    return new ReceiverRead.Asleep();
                case ReplyStatus.Resend when resends < MaxResends:
                    resends++;
                    if (!channel.TrySetFeature(BatteryQuery())) return new ReceiverRead.Disconnected();
                    break;
                default:
                    return new ReceiverRead.Unchanged();
            }

            sleep(50);
            Array.Clear(reply);
            if (!channel.TryGetFeature(reply)) return new ReceiverRead.Disconnected();
        }
    }

    private static Reply Battery(byte percent, byte charging) => new(ReplyStatus.Battery, Math.Min((int)percent, 100), charging == 1);
}
