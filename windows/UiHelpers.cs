using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Pulse;

public static class UiHelpers
{
    public static readonly Color TealColor = Color.FromArgb(255, 22, 184, 145);
    public static readonly Color[] AvatarPalette =
    [
        Color.FromArgb(255, 22, 184, 145),  // Teal
        Color.FromArgb(255, 72, 124, 255),  // Blue
        Color.FromArgb(255, 118, 92, 240),  // Indigo
        Color.FromArgb(255, 240, 137, 66),  // Orange
        Color.FromArgb(255, 218, 71, 119)   // Pink
    ];

    public static Color ParseHex(string? hex, Color fallback = default)
    {
        if (string.IsNullOrWhiteSpace(hex) || !hex.StartsWith('#')) return fallback;
        var raw = hex.TrimStart('#');
        if (raw.Length == 6 && uint.TryParse(raw, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
        {
            return Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }
        if (raw.Length == 8 && uint.TryParse(raw, System.Globalization.NumberStyles.HexNumber, null, out var argb))
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }
        return fallback;
    }

    public static SolidColorBrush HexBrush(string? hex, Color fallback = default) => new(ParseHex(hex, fallback));

    public static Brush ThemeBrush(string key, Color fallback)
    {
        if (Application.Current.Resources.TryGetValue(key, out var val) && val is Brush brush)
        {
            return brush;
        }
        return new SolidColorBrush(fallback);
    }

    public static FontFamily FontFor(string? name) => new(name switch
    {
        "Serif" => "Georgia",
        "Mono" => "Consolas",
        _ => "Segoe UI Variable"
    });

    public static Border CreatePanel(UIElement child, double padding = 20, double radius = 18) => new()
    {
        CornerRadius = new CornerRadius(radius),
        Padding = new Thickness(padding),
        Background = ThemeBrush("PulsePanelBackground", Color.FromArgb(166, 32, 35, 42)),
        BorderBrush = ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
        BorderThickness = new Thickness(1),
        Child = child
    };

    public static TextBlock SecondaryText(string text, double size = 13) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static TextBlock HeadingText(string text, double size = 18, bool bold = true) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        FontFamily = FontFor("Default"),
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    public static Border CreateGrowthBadge(string growth)
    {
        var isLoss = growth.Contains('-', StringComparison.Ordinal);
        var fg = ThemeBrush(isLoss ? "PulseLossBrush" : "PulseGainBrush",
            isLoss ? Color.FromArgb(255, 248, 113, 113) : Color.FromArgb(255, 74, 222, 128));
        var bg = ThemeBrush(isLoss ? "PulseLossBgBrush" : "PulseGainBgBrush",
            isLoss ? Color.FromArgb(40, 239, 68, 68) : Color.FromArgb(40, 34, 197, 94));

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        row.Children.Add(new FontIcon
        {
            Glyph = isLoss ? "\uE74B" : "\uE74A",
            FontSize = 10,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(new TextBlock
        {
            Text = growth,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = fg,
            VerticalAlignment = VerticalAlignment.Center
        });

        var badge = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 4, 9, 4),
            Background = bg,
            Child = row,
            VerticalAlignment = VerticalAlignment.Center
        };
        ToolTipService.SetToolTip(badge, "Change from the previous period");
        return badge;
    }

    public static string CurrencyPrefix(string currency) => currency switch
    {
        "USD" => "$",
        "EUR" => "€",
        "GBP" => "£",
        "JPY" => "¥",
        "INR" => "₹",
        "CAD" => "CA$",
        _ => currency + " "
    };

    public static string FormatShortDate(string? reportDay, int index, int count, bool endsYesterday)
    {
        if (!DateOnly.TryParseExact(reportDay, "yyyy-MM-dd", out var anchor))
        {
            anchor = DateOnly.FromDateTime(DateTime.Now);
        }
        var date = anchor.AddDays(index - count + (endsYesterday ? 0 : 1));
        return date.ToString("MMM d");
    }
}
