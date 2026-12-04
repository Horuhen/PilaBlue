using System.Text;

namespace PilaBlue.Agent;

/// <summary>Cleans untrusted text (device names come from the device) for display.</summary>
internal static class SafeText
{
    /// <summary>
    /// Drops control characters and keeps at most <paramref name="maxLength"/> UTF-16 units, cutting only
    /// between characters (never inside an emoji). When text is cut, <paramref name="ellipsis"/> is appended
    /// and still counts towards the limit.
    /// </summary>
    public static string Clean(string text, int maxLength, string ellipsis = "")
    {
        ArgumentNullException.ThrowIfNull(text);
        var sb = new StringBuilder(Math.Min(text.Length, maxLength));
        var runes = text.EnumerateRunes().Where(r => !Rune.IsControl(r)).ToList();
        int total = runes.Sum(r => r.Utf16SequenceLength);
        int budget = total <= maxLength ? maxLength : maxLength - ellipsis.Length;

        foreach (var rune in runes)
        {
            if (sb.Length + rune.Utf16SequenceLength > budget) break;
            sb.Append(rune.ToString());
        }

        if (total > maxLength) sb.Append(ellipsis);
        return sb.ToString();
    }
}
