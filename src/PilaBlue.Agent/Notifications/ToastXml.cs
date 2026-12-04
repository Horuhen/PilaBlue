using System.Security;

namespace PilaBlue.Agent.Notifications;

/// <summary>Builds toast notification XML from untrusted text (device names come from the device).</summary>
internal static class ToastXml
{
    public const int MaxFieldLength = 200;

    public static string Build(string title, string body)
        => $"""<toast><visual><binding template="ToastGeneric"><text>{Clean(title)}</text><text>{Clean(body)}</text></binding></visual></toast>""";

    private static string Clean(string text) => SecurityElement.Escape(SafeText.Clean(text, MaxFieldLength));
}
