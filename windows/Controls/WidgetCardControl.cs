using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Pulse.Core;
using Windows.Foundation;
using Windows.UI;
using PathShape = Microsoft.UI.Xaml.Shapes.Path;

namespace Pulse.Controls;

/// <summary>
/// Shared widget card renderer used by gallery thumbnails, editor live preview,
/// and floating desktop widget windows. Mirrors mac/Shared.swift Card + Tile.
/// </summary>
public sealed class WidgetCardControl : UserControl
{
    public double MeasuredUnclippedHeight { get; private set; }

    public WidgetCardControl(
        IReadOnlyDictionary<string, string> config,
        Report report,
        Size? fixedSize = null,
        bool? forceDark = null,
        bool isDesktopWidget = false)
    {
        var family = config.GetValueOrDefault("Family", "Medium");
        var isSmall = family == "Small";
        var isLarge = family == "Large";
        var isCompact = config.GetValueOrDefault("Density", "Regular") == "Compact";
        var background = config.GetValueOrDefault("Background", "System");
        var accent = UiHelpers.ParseHex(config.GetValueOrDefault("Accent", "#16B891"), UiHelpers.TealColor);
        var surface = UiHelpers.ParseHex(config.GetValueOrDefault("Surface", "#152336"), Color.FromArgb(255, 21, 35, 54));

        Color Tint(string key)
        {
            var raw = config.GetValueOrDefault(key, "Accent");
            return raw.StartsWith('#') ? UiHelpers.ParseHex(raw, accent) : accent;
        }

        var useDarkText = background is "System" or "Glass" && forceDark == false;
        var textSetting = config.GetValueOrDefault("Text", "Auto");
        Color ink;
        if (textSetting.StartsWith('#'))
        {
            ink = UiHelpers.ParseHex(textSetting, Colors.White);
        }
        else if (background is "Solid" or "Gradient" or "OLED")
        {
            ink = Colors.White;
        }
        else
        {
            ink = useDarkText ? Color.FromArgb(255, 20, 24, 31) : Color.FromArgb(255, 245, 247, 250);
        }

        var secondaryInk = Color.FromArgb(170, ink.R, ink.G, ink.B);
        var inkBrush = new SolidColorBrush(ink);
        var secondaryBrush = new SolidColorBrush(secondaryInk);

        var alignment = config.GetValueOrDefault("Alignment", "Start");
        var horizAlign = alignment switch
        {
            "Center" => HorizontalAlignment.Center,
            "End" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Left
        };
        var textAlign = alignment switch
        {
            "Center" => TextAlignment.Center,
            "End" => TextAlignment.Right,
            _ => TextAlignment.Left
        };

        var baseSpacing = double.TryParse(config.GetValueOrDefault("Spacing", "8"), out var sp) ? sp : 8;
        var stack = new StackPanel { Spacing = baseSpacing * (isCompact ? 0.5 : 1.0) };

        var periodLabel = (report.Status.Contains("Sample", StringComparison.OrdinalIgnoreCase) ? "Sample · " : "") +
                          config.GetValueOrDefault("Period", "Today");
        stack.Children.Add(new TextBlock
        {
            Text = periodLabel,
            FontSize = 11.5,
            Foreground = secondaryBrush,
            HorizontalAlignment = horizAlign,
            TextAlignment = textAlign,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        var parts = config.GetValueOrDefault("Parts", "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var part in parts)
        {
            switch (part)
            {
                case "Earnings":
                    var fontSize = double.TryParse(config.GetValueOrDefault("Size", "32"), out var fs) ? fs : 32;
                    if (isSmall && fontSize > 32) fontSize = 30;
                    stack.Children.Add(new TextBlock
                    {
                        Text = report.Earnings,
                        FontSize = fontSize,
                        FontWeight = config.GetValueOrDefault("Weight", "Bold") == "Regular"
                            ? FontWeights.Normal
                            : FontWeights.Bold,
                        FontFamily = UiHelpers.FontFor(config.GetValueOrDefault("Font", "Default")),
                        Foreground = inkBrush,
                        HorizontalAlignment = horizAlign,
                        TextAlignment = textAlign,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        MaxLines = 1
                    });
                    break;

                case "Growth":
                    if (!string.IsNullOrEmpty(report.Growth))
                    {
                        var isLoss = report.Growth.Contains('-', StringComparison.Ordinal);
                        var gColor = Tint(isLoss ? "Loss" : "Gain");
                        stack.Children.Add(new TextBlock
                        {
                            Text = (isLoss ? "▼ " : "▲ ") + report.Growth,
                            FontSize = isLarge ? 14 : 12.5,
                            FontWeight = FontWeights.SemiBold,
                            Foreground = new SolidColorBrush(gColor),
                            HorizontalAlignment = horizAlign,
                            TextAlignment = textAlign
                        });
                    }
                    break;

                case "Chart":
                    if (report.Trend.Length > 0)
                    {
                        var chartH = isSmall ? 28 : isLarge ? (isCompact ? 76 : 112) : (isCompact ? 30 : 40);
                        stack.Children.Add(BuildMiniChart(
                            report.Trend,
                            chartH,
                            config.GetValueOrDefault("Type", "Line") == "Bars",
                            config.GetValueOrDefault("Fill", "On") == "On",
                            config.GetValueOrDefault("Labels", "Off") == "On",
                            double.TryParse(config.GetValueOrDefault("Thickness", "3"), out var th) ? th : 3,
                            Tint("Chart color"),
                            secondaryBrush));
                    }
                    break;

                case "Top apps":
                    var maxCount = isSmall ? 1 : int.TryParse(config.GetValueOrDefault("Count", "3"), out var cnt) ? cnt : 3;
                    var showNames = config.GetValueOrDefault("Names", "On") != "Off";
                    for (var i = 0; i < Math.Min(report.Ranking.Length, maxCount); i++)
                    {
                        var name = showNames ? report.Ranking[i][0] : $"#{i + 1}";
                        var val = report.Ranking[i][1];
                        stack.Children.Add(CreateStatRow(name, val, secondaryBrush, inkBrush, isLarge ? 13 : 11.5));
                    }
                    break;

                case "Metrics":
                    foreach (var key in report.Metrics.Keys.OrderBy(k => k, StringComparer.Ordinal))
                    {
                        stack.Children.Add(CreateStatRow(
                            key,
                            WidgetConfigHelper.FormatMetricValue(report.Metrics[key]),
                            secondaryBrush,
                            inkBrush,
                            isLarge ? 13 : 11.5));
                    }
                    break;

                case "Goal":
                    var goalBar = new ProgressBar
                    {
                        Maximum = 1,
                        Value = Math.Clamp(report.Goal, 0, 1),
                        Foreground = new SolidColorBrush(Tint("Goal color")),
                        Background = new SolidColorBrush(Color.FromArgb(40, ink.R, ink.G, ink.B)),
                        Height = 6,
                        CornerRadius = new CornerRadius(3)
                    };
                    stack.Children.Add(goalBar);
                    break;
            }
        }

        var padding = isCompact ? 12 : 16;
        var card = new Border
        {
            CornerRadius = new CornerRadius(isDesktopWidget ? 8 : 22),
            Padding = new Thickness(padding),
            Child = stack
        };

        card.Background = background switch
        {
            "OLED" => new SolidColorBrush(Colors.Black),
            "Solid" => new SolidColorBrush(surface),
            "Gradient" => CreateGradient(surface, accent),
            "Glass" => isDesktopWidget
                ? new SolidColorBrush(Colors.Transparent)
                : new SolidColorBrush(useDarkText
                    ? Color.FromArgb(165, 255, 255, 255)
                    : Color.FromArgb(140, 28, 34, 48)),
            _ => new SolidColorBrush(useDarkText
                ? Color.FromArgb(245, 250, 251, 253)
                : Color.FromArgb(240, 32, 35, 42))
        };

        if (isDesktopWidget)
        {
            card.BorderThickness = new Thickness(0);
        }
        else
        {
            card.BorderBrush = new SolidColorBrush(useDarkText
                ? Color.FromArgb(28, 0, 0, 0)
                : Color.FromArgb(30, 255, 255, 255));
            card.BorderThickness = new Thickness(1);
        }

        if (fixedSize is Size sz)
        {
            card.Width = sz.Width;
            card.Height = sz.Height;
            stack.Measure(new Size(Math.Max(10, sz.Width - padding * 2), double.PositiveInfinity));
            MeasuredUnclippedHeight = stack.DesiredSize.Height + padding * 2;
        }

        if (forceDark is bool dark)
        {
            card.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
        }

        Content = card;
    }

    private static Grid CreateStatRow(string label, string value, Brush labelBrush, Brush valueBrush, double fontSize)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new TextBlock
        {
            Text = label,
            FontSize = fontSize,
            Foreground = labelBrush,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var right = new TextBlock
        {
            Text = value,
            FontSize = fontSize,
            FontWeight = FontWeights.Medium,
            Foreground = valueBrush
        };
        Grid.SetColumn(right, 1);
        grid.Children.Add(left);
        grid.Children.Add(right);
        return grid;
    }

    private static LinearGradientBrush CreateGradient(Color start, Color end)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        brush.GradientStops.Add(new GradientStop { Color = start, Offset = 0 });
        brush.GradientStops.Add(new GradientStop { Color = end, Offset = 1 });
        return brush;
    }

    private static FrameworkElement BuildMiniChart(
        double[] trend,
        double height,
        bool isBars,
        bool fillArea,
        bool showLabels,
        double thickness,
        Color chartColor,
        Brush labelBrush)
    {
        var canvas = new Canvas { Height = height, HorizontalAlignment = HorizontalAlignment.Stretch };
        canvas.SizeChanged += (_, _) =>
        {
            canvas.Children.Clear();
            var w = canvas.ActualWidth;
            if (w < 10 || trend.Length == 0) return;

            var labelReserve = showLabels ? 34 : 0;
            var plotW = Math.Max(10, w - labelReserve);
            var maxVal = Math.Max(0.01, trend.Max());

            if (isBars)
            {
                var step = plotW / trend.Length;
                for (var i = 0; i < trend.Length; i++)
                {
                    var barH = Math.Max(2, height * Math.Max(0, trend[i]) / maxVal);
                    var bar = new Rectangle
                    {
                        Width = Math.Max(2, step * 0.65),
                        Height = barH,
                        RadiusX = 2,
                        RadiusY = 2,
                        Fill = new SolidColorBrush(chartColor)
                    };
                    Canvas.SetLeft(bar, i * step + step * 0.17);
                    Canvas.SetTop(bar, height - barH);
                    canvas.Children.Add(bar);
                }
            }
            else
            {
                var coords = new Point[trend.Length];
                for (var i = 0; i < trend.Length; i++)
                {
                    var x = trend.Length == 1 ? plotW / 2 : plotW * i / (trend.Length - 1);
                    var y = height - 2 - (height - 4) * (Math.Max(0, trend[i]) / maxVal);
                    coords[i] = new Point(x, y);
                }

                if (fillArea && coords.Length >= 2)
                {
                    var areaFig = new PathFigure { StartPoint = new Point(coords[0].X, height), IsClosed = true };
                    foreach (var pt in coords) areaFig.Segments.Add(new LineSegment { Point = pt });
                    areaFig.Segments.Add(new LineSegment { Point = new Point(coords[^1].X, height) });
                    var areaGeo = new PathGeometry();
                    areaGeo.Figures.Add(areaFig);
                    var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                    fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(80, chartColor.R, chartColor.G, chartColor.B), Offset = 0 });
                    fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, chartColor.R, chartColor.G, chartColor.B), Offset = 1 });
                    canvas.Children.Add(new PathShape { Data = areaGeo, Fill = fill });
                }

                var lineFig = new PathFigure { StartPoint = coords[0], IsClosed = false };
                for (var i = 1; i < coords.Length; i++) lineFig.Segments.Add(new LineSegment { Point = coords[i] });
                var lineGeo = new PathGeometry();
                lineGeo.Figures.Add(lineFig);
                canvas.Children.Add(new PathShape
                {
                    Data = lineGeo,
                    Stroke = new SolidColorBrush(chartColor),
                    StrokeThickness = thickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }

            if (showLabels)
            {
                var maxText = new TextBlock { Text = $"{maxVal:N0}", FontSize = 9.5, Foreground = labelBrush };
                Canvas.SetLeft(maxText, plotW + 4);
                Canvas.SetTop(maxText, -2);
                canvas.Children.Add(maxText);

                var minText = new TextBlock { Text = "0", FontSize = 9.5, Foreground = labelBrush };
                Canvas.SetLeft(minText, plotW + 4);
                Canvas.SetTop(minText, Math.Max(0, height - 13));
                canvas.Children.Add(minText);
            }
        };

        return canvas;
    }
}
