using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PilaBlue.Core.Devices;
using Windows.UI;

namespace PilaBlue.Settings;

/// <summary>Small helpers to build the panel's controls in code.</summary>
internal static class Ui
{
    public static StackPanel Page(params UIElement[] children)
    {
        var panel = new StackPanel { Spacing = 8, Padding = new Thickness(16, 8, 16, 16) };
        foreach (var c in children) panel.Children.Add(c);
        return panel;
    }

    public static TextBlock SectionHeader(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"],
        Margin = new Thickness(0, 8, 0, 0),
    };

    public static TextBlock Caption(string text) => new()
    {
        Text = text,
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>A rounded card that groups settings, in the Windows 11 style.</summary>
    public static Border Card(params UIElement[] children)
    {
        var stack = new StackPanel { Spacing = 10 };
        foreach (var c in children) stack.Children.Add(c);
        return new Border
        {
            Child = stack,
            Padding = new Thickness(14, 12, 14, 12),
            CornerRadius = new CornerRadius(8),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
        };
    }

    /// <summary>Label on the left, control on the right.</summary>
    public static Grid Row(string label, FrameworkElement control)
    {
        var grid = new Grid { ColumnSpacing = 12 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(text);
        grid.Children.Add(control);
        return grid;
    }

    public static ToggleSwitch Toggle(bool value, Action<bool> changed)
    {
        var t = new ToggleSwitch { IsOn = value, OnContent = "", OffContent = "", MinWidth = 0 };
        t.Toggled += (_, _) => changed(t.IsOn);
        return t;
    }

    public static NumberBox Number(int value, int min, int max, Action<int> changed)
    {
        var n = new NumberBox
        {
            Value = value,
            Minimum = min,
            Maximum = max,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            SmallChange = 1,
            Width = 110,
        };
        n.ValueChanged += (_, e) =>
        {
            if (double.IsNaN(e.NewValue)) { n.Value = e.OldValue; return; }
            changed((int)Math.Clamp(Math.Round(e.NewValue), min, max));
        };
        return n;
    }

    public static RadioButtons Choice(string[] labels, int selected, Action<int> changed)
    {
        var r = new RadioButtons();
        foreach (var l in labels) r.Items.Add(l);
        r.SelectedIndex = selected;
        r.SelectionChanged += (_, _) => { if (r.SelectedIndex >= 0) changed(r.SelectedIndex); };
        return r;
    }

    public static FontIcon DeviceGlyph(DeviceKind kind) => new()
    {
        Glyph = kind switch
        {
            DeviceKind.Mouse => "",
            DeviceKind.Keyboard => "",
            DeviceKind.Headset => "",
            DeviceKind.Gamepad => "",
            _ => "",
        },
        FontSize = 18,
    };

    public static Color ParseColor(string hex)
    {
        uint v = Convert.ToUInt32(hex[1..], 16);
        return Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
