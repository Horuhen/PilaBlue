using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using PilaBlue.Core.Geometry;
using PilaBlue.Core.Localization;
using PilaBlue.Settings.Pages;
using Windows.Graphics;
using Windows.System;

namespace PilaBlue.Settings;

/// <summary>The PilaBlue panel: a compact window shown above the widget.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The session is disposed when the window closes (Closed event).")]
internal sealed partial class MainWindow : Window
{
    private const int WidthDip = 400;
    private const int HeightDip = 600;
    private const int GapDip = 8;

    private readonly SettingsSession session;
    private readonly PanelPages pages;
    private readonly Grid root = new();
    private readonly NavigationView tabs = new()
    {
        PaneDisplayMode = NavigationViewPaneDisplayMode.Top,
        IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
        IsSettingsVisible = false,
        IsPaneToggleButtonVisible = false,
        AlwaysShowHeader = false,
    };
    private readonly ScrollViewer content = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    private static readonly string[] TabKeys = ["Tab.Devices", "Tab.General", "Tab.Appearance", "Tab.Widget", "Tab.Notifications", "Tab.About"];
    private static readonly string[] TabGlyphs = ["", "", "", "", "", ""];
    private Localizer strings;

    public MainWindow(RectI? anchor)
    {
        Title = SingleInstance.WindowTitle;
        SystemBackdrop = new MicaBackdrop();

        session = new SettingsSession(DispatcherQueue);
        strings = new Localizer(session.Current.Language, CultureInfo.CurrentUICulture);
        pages = new PanelPages(session, () => strings, OnLanguageChanged);
        session.DevicesChanged += () => { if (SelectedTab == 0 || SelectedTab == 4) ShowTab(SelectedTab); };
        session.SettingsChanged += OnLanguageChanged; // reload texts and redraw the open tab with the new values

        BuildLayout();
        Content = root;
        PlaceWindow(anchor);

        var esc = new KeyboardAccelerator { Key = VirtualKey.Escape };
        esc.Invoked += (_, e) => { e.Handled = true; Close(); };
        root.KeyboardAccelerators.Add(esc);

        Activated += (_, e) =>
        {
            // Behaves like a flyout: clicking elsewhere closes it.
            if (e.WindowActivationState == WindowActivationState.Deactivated && anchor is not null) Close();
        };
        Closed += (_, _) => session.Dispose();
    }

    private int SelectedTab => tabs.SelectedItem is NavigationViewItem { Tag: int i } ? i : 0;

    private void BuildLayout()
    {
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new Grid { Padding = new Thickness(16, 10, 8, 0) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new TextBlock { Text = "PilaBlue", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center };
        var close = new Button
        {
            Content = new FontIcon { Glyph = "", FontSize = 12 },
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
        };
        close.Click += (_, _) => Close();
        ToolTipService.SetToolTip(close, strings["Common.Close"]);
        Grid.SetColumn(close, 1);
        header.Children.Add(title);
        header.Children.Add(close);

        tabs.SelectionChanged += (_, _) => ShowTab(SelectedTab);
        tabs.Content = content;
        BuildTabs(0);

        Grid.SetRow(tabs, 1);
        Grid.SetRowSpan(tabs, 2);
        root.Children.Add(header);
        root.Children.Add(tabs);
    }

    private void BuildTabs(int select)
    {
        tabs.MenuItems.Clear();
        for (int i = 0; i < TabKeys.Length; i++)
            tabs.MenuItems.Add(new NavigationViewItem { Content = strings[TabKeys[i]], Icon = new FontIcon { Glyph = TabGlyphs[i] }, Tag = i });
        tabs.SelectedItem = tabs.MenuItems[select];
        ShowTab(select);
    }

    private void ShowTab(int index) => content.Content = index switch
    {
        1 => pages.General(),
        2 => pages.Appearance(),
        3 => pages.Widget(),
        4 => pages.Notifications(),
        5 => pages.About(),
        _ => pages.Devices(),
    };

    private void OnLanguageChanged()
    {
        strings = new Localizer(session.Current.Language, CultureInfo.CurrentUICulture);
        BuildTabs(SelectedTab);
    }

    /// <summary>Above the widget (aligned to its right edge) when anchored; centered otherwise.</summary>
    private void PlaceWindow(RectI? anchor)
    {
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        double scale = GetDpiForWindow(hwnd) / 96.0;
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsMaximizable = false;
            p.IsMinimizable = false;
            p.IsResizable = false;
            p.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false); // our own header has the close button
        }

        int w = (int)(WidthDip * scale), h = (int)(HeightDip * scale);
        if (anchor is not { } a)
        {
            AppWindow.Resize(new SizeInt32(w, h));
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
            AppWindow.Move(new PointInt32(area.X + ((area.Width - w) / 2), area.Y + ((area.Height - h) / 2)));
            return;
        }

        var work = DisplayArea.GetFromPoint(new PointInt32(a.Left + (a.Width / 2), a.Top + (a.Height / 2)), DisplayAreaFallback.Primary).WorkArea;
        scale = Math.Max(scale, 1.0);
        int gap = (int)(GapDip * scale);
        int x = Math.Clamp(a.Right - w, work.X, work.X + work.Width - w);
        int y = Math.Clamp(a.Top - h - gap, work.Y, work.Y + work.Height - h);
        AppWindow.MoveAndResize(new RectInt32(x, y, w, h));
    }

    [LibraryImport("user32.dll")]
    private static partial uint GetDpiForWindow(nint hwnd);
}
