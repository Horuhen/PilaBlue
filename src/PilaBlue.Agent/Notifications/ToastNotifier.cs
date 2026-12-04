using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace PilaBlue.Agent.Notifications;

/// <summary>
/// Shows Windows toast notifications. Requires package identity (MSIX); when running
/// unpackaged (development) it only logs.
/// </summary>
internal sealed class ToastNotifier
{
    private readonly Windows.UI.Notifications.ToastNotifier? notifier;

    public ToastNotifier()
    {
        try
        {
            notifier = ToastNotificationManager.CreateToastNotifier();
        }
        catch (Exception ex)
        {
            Log.Info("Toast", $"unavailable without package identity ({ex.GetType().Name})");
        }
    }

    public void Show(string title, string body)
    {
        Log.Info("Toast", $"{title} | {body}");
        if (notifier is null) return;
        try
        {
            var xml = new XmlDocument();
            xml.LoadXml(ToastXml.Build(title, body));
            notifier.Show(new ToastNotification(xml));
        }
        catch (Exception ex)
        {
            Log.Error("Toast", ex);
        }
    }
}
