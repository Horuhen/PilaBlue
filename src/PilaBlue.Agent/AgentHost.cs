using System.Globalization;
using PilaBlue.Core;
using PilaBlue.Core.Localization;
using PilaBlue.Core.Settings;

namespace PilaBlue.Agent;

/// <summary>Wires the agent's pieces together. Lives on the UI thread.</summary>
internal sealed class AgentHost : IDisposable
{
    private readonly MessageWindow messages;

    public AgentHost()
    {
        Settings = SettingsStore.Load(AppPaths.SettingsFile);
        Strings = new Localizer(Settings.Language, CultureInfo.CurrentUICulture);
        messages = new MessageWindow();
        messages.OpenPanelRequested += OnOpenPanelRequested;
        Log.Info("Agent", $"started, data={AppPaths.DataDirectory}, language={Strings.Language}");
    }

    public AppSettings Settings { get; private set; }

    public Localizer Strings { get; private set; }

    private void OnOpenPanelRequested()
    {
        Log.Info("Agent", "OpenPanelRequested");
        SettingsLauncher.Open(anchor: null);
    }

    public void Dispose() => messages.Dispose();
}
