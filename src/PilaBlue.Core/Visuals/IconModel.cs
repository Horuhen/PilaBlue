using System.Globalization;
using PilaBlue.Core.Settings;

namespace PilaBlue.Core.Visuals;

/// <summary>Which part of the drawing takes the level color.</summary>
public enum IconColorTarget
{
    /// <summary>The battery outline (battery with percentage).</summary>
    Outline,

    /// <summary>The device's own icon, e.g. the mouse (icon only).</summary>
    Glyph,

    /// <summary>The percentage text (number only).</summary>
    Text,
}

/// <summary>What to draw for one device, independent of how it is rendered.</summary>
public sealed record IconVisual(string ColorHex, double FillFraction, string? Text, bool DrawBattery, IconColorTarget ColorTarget);

/// <summary>Maps a battery reading and the user's settings to an <see cref="IconVisual"/>.</summary>
public static class IconModel
{
    public const string UnknownColor = "#8B949E";

    public static IconVisual Compute(int? percent, bool? isCharging, AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        string color;
        string? text;
        double fill;
        if (percent is null)
        {
            color = UnknownColor;
            text = "?";
            fill = 0;
        }
        else
        {
            int p = Math.Clamp(percent.Value, 0, 100);
            color = isCharging == true ? settings.Colors.Charging
                : p > settings.HighThreshold ? settings.Colors.High
                : p > settings.LowThreshold ? settings.Colors.Medium
                : settings.Colors.Low;
            text = p.ToString(CultureInfo.InvariantCulture);
            fill = p / 100.0;
        }

        return settings.IconStyle switch
        {
            IconStyle.IconOnly => new IconVisual(color, fill, null, DrawBattery: false, IconColorTarget.Glyph),
            IconStyle.NumberOnly => new IconVisual(color, fill, text, DrawBattery: false, IconColorTarget.Text),
            _ => new IconVisual(color, fill, text, DrawBattery: true, IconColorTarget.Outline),
        };
    }
}
