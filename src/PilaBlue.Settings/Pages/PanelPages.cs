using System.Globalization;
using System.Reflection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using PilaBlue.Core;
using PilaBlue.Core.Devices;
using PilaBlue.Core.Localization;
using PilaBlue.Core.Monitors;
using PilaBlue.Core.Settings;
using PilaBlue.Core.State;
using PilaBlue.Core.Visuals;

namespace PilaBlue.Settings.Pages;

/// <summary>Builds the content of each tab.</summary>
internal sealed class PanelPages(SettingsSession session, Func<Localizer> strings, Action languageChanged)
{
    public const string RepositoryUrl = "https://github.com/Horuhen/PilaBlue";
    public const string PrivacyUrl = "https://horuhen.github.io/PilaBlue/privacy.html";

    private static readonly (string Code, string Name)[] LanguageNames =
    [
        ("en-US", "English"), ("es-419", "Español (Latinoamérica)"), ("pt-BR", "Português (Brasil)"), ("fr-FR", "Français"), ("de-DE", "Deutsch"),
    ];

    private AppSettings S => session.Current;

    private Localizer L => strings();

    public UIElement Devices()
    {
        var list = new StackPanel { Spacing = 8 };
        if (session.KnownDevices.Count == 0) list.Children.Add(Ui.Caption(L["Devices.Empty"]));
        // The agent decides the groups (GroupId); the panel only shows them.
        foreach (var members in session.KnownDevices.GroupBy(e => e.GroupId ?? e.DeviceId, StringComparer.Ordinal))
        {
            var d = members.FirstOrDefault(e => e.DeviceId == members.Key) ?? members.First();
            var live = members.FirstOrDefault(e => e.IsConnected);
            string status = live is null ? L["Devices.Disconnected"]
                : live.LastPercent is null ? L["Devices.Unknown"]
                : L[$"Devices.ConnectedVia.{live.Transport}"];
            var name = new StackPanel { Spacing = 2 };
            name.Children.Add(new TextBlock { Text = d.Name, TextTrimming = TextTrimming.CharacterEllipsis });
            name.Children.Add(Ui.Caption(status));

            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var glyph = IconPicker(d);
            var percent = new TextBlock
            {
                Text = live?.LastPercent is int p ? string.Create(CultureInfo.CurrentCulture, $"{p} %") : "—",
                Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"],
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(name, 1);
            Grid.SetColumn(percent, 2);
            row.Children.Add(glyph);
            row.Children.Add(name);
            row.Children.Add(percent);
            if (GroupAction([.. members]) is { } action)
            {
                Grid.SetColumn(action, 3);
                row.Children.Add(action);
            }

            list.Children.Add(Ui.Card(row));
        }

        return Ui.Page(list);
    }

    /// <summary>"Separate" for a joined pair, "Join" for a pair the user separated; nothing otherwise.</summary>
    private Button? GroupAction(IReadOnlyList<DeviceStateEntry> members)
    {
        string? receiverId;
        string label;
        bool join;
        if (members.Count > 1)
        {
            receiverId = members.FirstOrDefault(e => e.Transport == DeviceTransport.Receiver)?.DeviceId;
            (label, join) = (L["Devices.Separate"], false);
        }
        else
        {
            var e = members[0];
            receiverId = e.MergeCandidate is null ? null : e.Transport == DeviceTransport.Receiver ? e.DeviceId : e.MergeCandidate;
            if (receiverId is null || !S.SeparatedDevices.Contains(receiverId)) return null;
            (label, join) = (L["Devices.Join"], true);
        }

        if (receiverId is null) return null;
        var item = new MenuFlyoutItem { Text = label };
        item.Click += (_, _) =>
        {
            if (join) S.SeparatedDevices.Remove(receiverId);
            else if (!S.SeparatedDevices.Contains(receiverId)) S.SeparatedDevices.Add(receiverId);
            session.Changed();
        };
        var menu = new MenuFlyout();
        menu.Items.Add(item);

        var button = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 14 },
            Padding = new Thickness(8),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Flyout = menu,
        };
        ToolTipService.SetToolTip(button, L["Devices.More"]);
        AutomationProperties.SetName(button, $"{L["Devices.More"]}: {members[0].Name}");
        return button;
    }

    /// <summary>The device's icon as a button; its menu picks "automatic" or a fixed icon.</summary>
    private Button IconPicker(DeviceStateEntry d)
    {
        var icon = Ui.DeviceGlyph(S.IconFor(d.DeviceId, d.Kind));
        var button = new Button
        {
            Content = icon,
            Padding = new Thickness(8),
            VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        ToolTipService.SetToolTip(button, L["Devices.Icon"]);
        AutomationProperties.SetName(button, $"{L["Devices.Icon"]}: {d.Name}");

        var menu = new MenuFlyout();
        var items = new List<(ToggleMenuFlyoutItem Item, DeviceKind? Kind)>();
        void Add(string text, DeviceKind glyph, DeviceKind? kind)
        {
            var item = new ToggleMenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = DeviceGlyphs.For(glyph) } };
            item.Click += (_, _) =>
            {
                if (kind is { } k) S.DeviceIcons[d.DeviceId] = k.ToString();
                else S.DeviceIcons.Remove(d.DeviceId);
                session.Changed();
                icon.Glyph = DeviceGlyphs.For(S.IconFor(d.DeviceId, d.Kind));
            };
            menu.Items.Add(item);
            items.Add((item, kind));
        }

        Add(L["Devices.Icon.Auto"], d.Kind, null);
        menu.Items.Add(new MenuFlyoutSeparator());
        foreach (var kind in Enum.GetValues<DeviceKind>()) Add(L[DeviceGlyphs.NameKey(kind)], kind, kind);
        menu.Opening += (_, _) =>
        {
            DeviceKind? chosen = S.DeviceIcons.TryGetValue(d.DeviceId, out var n) ? SettingsValidator.ParseKind(n) : null;
            foreach (var (item, kind) in items) item.IsChecked = kind == chosen;
        };

        button.Flyout = menu;
        return button;
    }

    public UIElement General()
    {
        var language = new ComboBox { MinWidth = 200 };
        language.Items.Add(L["General.Language.System"]);
        foreach (var (_, name) in LanguageNames) language.Items.Add(name);
        int idx = Array.FindIndex(LanguageNames, l => l.Code == S.Language);
        language.SelectedIndex = idx < 0 ? 0 : idx + 1;
        language.SelectionChanged += (_, _) =>
        {
            S.Language = language.SelectedIndex <= 0 ? Languages.System : LanguageNames[language.SelectedIndex - 1].Code;
            session.Changed();
            languageChanged();
        };

        return Ui.Page(Ui.Card(
            Ui.Row(L["General.Language"], language),
            Ui.Row(L["General.StartWithWindows"], Ui.Toggle(S.StartWithWindows, v => { S.StartWithWindows = v; session.Changed(); })),
            Ui.Row(L["General.Interval"] + " (" + L.Format("General.Interval.Minutes", "1–30") + ")",
                Ui.Number(S.ReadIntervalMinutes, SettingsValidator.MinInterval, SettingsValidator.MaxInterval, v => { S.ReadIntervalMinutes = v; session.Changed(); }))));
    }

    public UIElement Appearance()
    {
        var style = Ui.Choice(
            [L["Appearance.Style.BatteryWithPercent"], L["Appearance.Style.IconOnly"], L["Appearance.Style.NumberOnly"]],
            (int)S.IconStyle,
            i => { S.IconStyle = (IconStyle)i; session.Changed(); });

        var colors = new StackPanel { Spacing = 10 };
        void Rebuild()
        {
            colors.Children.Clear();
            colors.Children.Add(ColorRow(L["Appearance.Color.High"], () => S.Colors.High, v => S.Colors.High = v));
            colors.Children.Add(ColorRow(L["Appearance.Color.Medium"], () => S.Colors.Medium, v => S.Colors.Medium = v));
            colors.Children.Add(ColorRow(L["Appearance.Color.Low"], () => S.Colors.Low, v => S.Colors.Low = v));
            colors.Children.Add(ColorRow(L["Appearance.Color.Charging"], () => S.Colors.Charging, v => S.Colors.Charging = v));
        }

        Rebuild();
        var reset = new Button { Content = L["Appearance.ResetColors"] };
        reset.Click += (_, _) => { S.Colors = new ColorSettings(); session.Changed(); Rebuild(); };

        return Ui.Page(
            Ui.SectionHeader(L["Appearance.Style"]),
            Ui.Card(style),
            Ui.SectionHeader(L["Appearance.Colors"]),
            Ui.Card(
                Ui.Row(L["Appearance.HighThreshold"], Ui.Number(S.HighThreshold, 2, 99, v => { S.HighThreshold = v; session.Changed(); })),
                Ui.Row(L["Appearance.LowThreshold"], Ui.Number(S.LowThreshold, 1, 98, v => { S.LowThreshold = v; session.Changed(); })),
                colors,
                reset));
    }

    private Grid ColorRow(string label, Func<string> get, Action<string> set)
    {
        var swatch = new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 28, Height = 18, RadiusX = 4, RadiusY = 4, Fill = new SolidColorBrush(Ui.ParseColor(get())) };
        var picker = new ColorPicker { Color = Ui.ParseColor(get()), IsAlphaEnabled = false, IsMoreButtonVisible = false, IsColorChannelTextInputVisible = false };
        picker.ColorChanged += (_, e) =>
        {
            set(Ui.ToHex(e.NewColor));
            swatch.Fill = new SolidColorBrush(e.NewColor);
            session.Changed();
        };
        var button = new Button { Content = swatch, Padding = new Thickness(6), Flyout = new Flyout { Content = picker, Placement = FlyoutPlacementMode.Left } };
        return Ui.Row(label, button);
    }

    public UIElement Widget()
    {
        var position = Ui.Choice(
            [L["Widget.Position.Right"], L["Widget.Position.Left"]],
            (int)S.Widget.Position,
            i => { S.Widget.Position = (WidgetPosition)i; session.Changed(); });

        var monitors = MonitorCatalog.GetMonitors();
        var screen = new ComboBox { MinWidth = 220 };
        foreach (var m in monitors) screen.Items.Add(m.IsPrimary ? L.Format("Widget.Monitor.Primary", m.FriendlyName) : m.FriendlyName);
        int sel = string.IsNullOrEmpty(S.Widget.MonitorId) ? -1 : monitors.ToList().FindIndex(m => m.Id == S.Widget.MonitorId);
        screen.SelectedIndex = sel >= 0 ? sel : monitors.ToList().FindIndex(m => m.IsPrimary);
        screen.SelectionChanged += (_, _) =>
        {
            if (screen.SelectedIndex < 0) return;
            var m = monitors[screen.SelectedIndex];
            S.Widget.MonitorId = m.IsPrimary ? "" : m.Id;
            session.Changed();
        };

        var noFit = Ui.Choice(
            [L["Widget.NoFit.MoveToOtherSide"], L["Widget.NoFit.HideAndNotify"]],
            (int)S.Widget.NoFit,
            i => { S.Widget.NoFit = (WidgetNoFitBehavior)i; session.Changed(); });

        return Ui.Page(
            Ui.SectionHeader(L["Widget.Position"]), Ui.Card(position),
            Ui.SectionHeader(L["Widget.Monitor"]), Ui.Card(screen),
            Ui.SectionHeader(L["Widget.NoFit"]), Ui.Card(noFit));
    }

    public UIElement Notifications()
    {
        var n = S.Notifications;
        var perDevice = new StackPanel { Spacing = 6 };
        foreach (var d in session.KnownDevices)
        {
            n.PerDevice.TryGetValue(d.DeviceId, out var mute);
            mute ??= new DeviceMute();
            var current = mute;
            var boxes = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            boxes.Children.Add(Check(L["Notifications.Connected"], !current.Connected, v => { current.Connected = !v; Store(d.DeviceId, current); }));
            boxes.Children.Add(Check(L["Notifications.Disconnected"], !current.Disconnected, v => { current.Disconnected = !v; Store(d.DeviceId, current); }));
            boxes.Children.Add(Check(L["Notifications.LowBattery"], !current.LowBattery, v => { current.LowBattery = !v; Store(d.DeviceId, current); }));
            var item = new StackPanel { Spacing = 2 };
            item.Children.Add(new TextBlock { Text = d.Name, TextTrimming = TextTrimming.CharacterEllipsis });
            item.Children.Add(boxes);
            perDevice.Children.Add(item);
        }

        if (session.KnownDevices.Count == 0) perDevice.Children.Add(Ui.Caption(L["Devices.Empty"]));

        return Ui.Page(
            Ui.Card(Ui.Row(L["Notifications.MuteAll"], Ui.Toggle(n.MuteAll, v => { n.MuteAll = v; session.Changed(); }))),
            Ui.SectionHeader(L["Notifications.Types"]),
            Ui.Card(
                Check(L["Notifications.Connected"], n.Connected, v => { n.Connected = v; session.Changed(); }),
                Check(L["Notifications.Disconnected"], n.Disconnected, v => { n.Disconnected = v; session.Changed(); }),
                Check(L["Notifications.LowBattery"], n.LowBattery, v => { n.LowBattery = v; session.Changed(); }),
                Ui.Row(L["Notifications.LowThreshold"], Ui.Number(S.LowThreshold, 1, 98, v => { S.LowThreshold = v; session.Changed(); }))),
            Ui.SectionHeader(L["Notifications.PerDevice"]),
            Ui.Caption(L["Notifications.PerDevice.Hint"]),
            Ui.Card(perDevice));
    }

    private void Store(string deviceId, DeviceMute mute)
    {
        S.Notifications.PerDevice[deviceId] = mute;
        session.Changed();
    }

    private static CheckBox Check(string label, bool value, Action<bool> changed)
    {
        var c = new CheckBox { Content = label, IsChecked = value, MinWidth = 0 };
        c.Checked += (_, _) => changed(true);
        c.Unchecked += (_, _) => changed(false);
        return c;
    }

    public UIElement About()
    {
        var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "1.0";
        return Ui.Page(Ui.Card(
            new TextBlock { Text = "PilaBlue", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] },
            Ui.Caption(L.Format("About.Version", version)),
            new TextBlock { Text = L["About.NoData"], TextWrapping = TextWrapping.Wrap },
            new TextBlock { Text = L["About.License"], TextWrapping = TextWrapping.Wrap },
            new HyperlinkButton { Content = L["About.Repository"], NavigateUri = new Uri(RepositoryUrl), Padding = new Thickness(0) },
            new HyperlinkButton { Content = L["About.Privacy"], NavigateUri = new Uri(PrivacyUrl), Padding = new Thickness(0) }));
    }
}
