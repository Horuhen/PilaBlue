using System.Security;
using System.Text;

namespace PilaBlue.Agent.Notifications;

/// <summary>Builds toast notification XML from untrusted text (device names come from the device).</summary>
internal static class ToastXml
{
    public const int MaxFieldLength = 200;

    public static string Build(string title, string body)
        => $"""<toast><visual><binding template="ToastGeneric"><text>{Clean(title)}</text><text>{Clean(body)}</text></binding></visual></toast>""";

    private static string Clean(string text)
    {
        var sb = new StringBuilder(Math.Min(text.Length, MaxFieldLength));
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsControl(rune)) continue;
            if (sb.Length + rune.Utf16SequenceLength > MaxFieldLength) break;
            sb.Append(rune.ToString());
        }

        return SecurityElement.Escape(sb.ToString());
    }
}
