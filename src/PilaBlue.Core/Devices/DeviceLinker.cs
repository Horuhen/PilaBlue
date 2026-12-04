namespace PilaBlue.Core.Devices;

/// <summary>A physical device that may be linked with its counterpart on the other transport.</summary>
public sealed record LinkCandidate(string DeviceId, string Name, DeviceTransport Transport);

/// <summary>Result of <see cref="DeviceLinker.Link"/>.</summary>
/// <param name="GroupOf">Physical id → group id (the Bluetooth member's id), only for linked devices.</param>
/// <param name="Partner">Physical id → id of its proposed counterpart, linked or separated by the user.</param>
public sealed record LinkResult(IReadOnlyDictionary<string, string> GroupOf, IReadOnlyDictionary<string, string> Partner);

/// <summary>
/// Pairs a Bluetooth device with the receiver device of the same physical product, by name:
/// one Bluetooth and one receiver candidate whose normalized names match; ambiguity never links.
/// </summary>
public static class DeviceLinker
{
    private static readonly string[] Suffixes = ["2.4ghz", "2.4g", "dongle", "receiver", "wireless", "usb", "-", "_", "(", ")"];

    /// <summary>Lower-case name without trailing transport words, separators and extra spaces.</summary>
    public static string Normalize(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Suffixes.Contains(words[^1])) words.RemoveAt(words.Count - 1);
        return string.Join(' ', words);
    }

    public static LinkResult Link(IEnumerable<LinkCandidate> seen, IReadOnlyCollection<string> separated)
    {
        ArgumentNullException.ThrowIfNull(seen);
        ArgumentNullException.ThrowIfNull(separated);
        var groupOf = new Dictionary<string, string>(StringComparer.Ordinal);
        var partner = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var sameName in seen.GroupBy(c => Normalize(c.Name), StringComparer.Ordinal))
        {
            var bt = sameName.Where(c => c.Transport == DeviceTransport.Bluetooth).ToList();
            var rx = sameName.Where(c => c.Transport == DeviceTransport.Receiver).ToList();
            if (bt.Count != 1 || rx.Count != 1) continue;

            string btId = bt[0].DeviceId, rxId = rx[0].DeviceId;
            partner[btId] = rxId;
            partner[rxId] = btId;
            if (separated.Contains(rxId)) continue;
            groupOf[btId] = btId;
            groupOf[rxId] = btId;
        }

        return new LinkResult(groupOf, partner);
    }
}
