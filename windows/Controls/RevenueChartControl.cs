using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using PathShape = Microsoft.UI.Xaml.Shapes.Path;

namespace Pulse.Controls;

/// <summary>
/// Vector area/line revenue chart with gridlines, axis ticks, and hover tooltip.
/// </summary>
public sealed class RevenueChartControl : UserControl
{
    private readonly double[] _points;
    private readonly string? _reportDay;
    private readonly bool _endsYesterday;
    private readonly string _currency;
    private readonly Canvas _canvas;
    private readonly Line _hoverLine;
    private readonly Ellipse _hoverDot;
    private readonly Border _tooltip;
    private readonly TextBlock _tooltipText;

    public RevenueChartControl(double[] points, string? reportDay, bool endsYesterday, string currency, double height = 170)
    {
        _points = points;
        _reportDay = reportDay;
        _endsYesterday = endsYesterday;
        _currency = currency;

        _canvas = new Canvas { Height = height, HorizontalAlignment = HorizontalAlignment.Stretch, Background = new SolidColorBrush(Colors.Transparent) };
        _hoverLine = new Line
        {
            Stroke = new SolidColorBrush(Color.FromArgb(110, 140, 150, 165)),
            StrokeThickness = 1,
            StrokeDashArray = [3, 3],
            Visibility = Visibility.Collapsed
        };
        _hoverDot = new Ellipse
        {
            Width = 10,
            Height = 10,
            Fill = new SolidColorBrush(UiHelpers.TealColor),
            Stroke = new SolidColorBrush(Colors.White),
            StrokeThickness = 2,
            Visibility = Visibility.Collapsed
        };
        _tooltipText = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold };
        _tooltip = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 5, 9, 5),
            Background = UiHelpers.ThemeBrush("PulsePanelBackground", Color.FromArgb(230, 30, 34, 42)),
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(40, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = _tooltipText,
            Visibility = Visibility.Collapsed
        };

        _canvas.SizeChanged += (_, _) => Redraw();
        _canvas.PointerMoved += OnPointerMoved;
        _canvas.PointerExited += (_, _) => HideHover();

        Content = _canvas;
    }

    private void HideHover()
    {
        _hoverLine.Visibility = Visibility.Collapsed;
        _hoverDot.Visibility = Visibility.Collapsed;
        _tooltip.Visibility = Visibility.Collapsed;
    }

    private void Redraw()
    {
        _canvas.Children.Clear();
        var w = _canvas.ActualWidth;
        var h = _canvas.ActualHeight;
        if (w < 40 || h < 40 || _points.Length == 0) return;

        const double topPad = 12;
        const double bottomPad = 24;
        const double rightPad = 56;
        const double leftPad = 8;

        var plotW = Math.Max(10, w - leftPad - rightPad);
        var plotH = Math.Max(10, h - topPad - bottomPad);
        var maxVal = Math.Max(0.01, _points.Max() * 1.12);

        var gridBrush = UiHelpers.ThemeBrush("PulseChartGridBrush", Color.FromArgb(32, 255, 255, 255));
        var axisBrush = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray);

        // Horizontal dashed gridlines + Y labels
        for (var g = 0; g <= 3; g++)
        {
            var ratio = g / 3.0;
            var y = topPad + plotH * (1 - ratio);
            _canvas.Children.Add(new Line
            {
                X1 = leftPad,
                X2 = leftPad + plotW,
                Y1 = y,
                Y2 = y,
                Stroke = gridBrush,
                StrokeThickness = 1,
                StrokeDashArray = [3, 4]
            });

            var labelVal = maxVal * ratio;
            var yLabel = new TextBlock
            {
                Text = $"{UiHelpers.CurrencyPrefix(_currency)}{labelVal:N0}",
                FontSize = 11,
                Foreground = axisBrush
            };
            Canvas.SetLeft(yLabel, leftPad + plotW + 8);
            Canvas.SetTop(yLabel, y - 8);
            _canvas.Children.Add(yLabel);
        }

        // Compute plotted points
        var coords = new Point[_points.Length];
        for (var i = 0; i < _points.Length; i++)
        {
            var x = _points.Length == 1
                ? leftPad + plotW / 2
                : leftPad + plotW * i / (_points.Length - 1);
            var y = topPad + plotH * (1 - Math.Max(0, _points[i]) / maxVal);
            coords[i] = new Point(x, y);
        }

        // Area fill
        if (coords.Length >= 2)
        {
            var areaFig = new PathFigure { StartPoint = new Point(coords[0].X, topPad + plotH), IsClosed = true };
            foreach (var pt in coords) areaFig.Segments.Add(new LineSegment { Point = pt });
            areaFig.Segments.Add(new LineSegment { Point = new Point(coords[^1].X, topPad + plotH) });
            var areaGeo = new PathGeometry();
            areaGeo.Figures.Add(areaFig);

            var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(88, 22, 184, 145), Offset = 0 });
            fill.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, 22, 184, 145), Offset = 1 });
            _canvas.Children.Add(new PathShape { Data = areaGeo, Fill = fill });
        }

        // Line stroke
        var lineFig = new PathFigure { StartPoint = coords[0], IsClosed = false };
        for (var i = 1; i < coords.Length; i++) lineFig.Segments.Add(new LineSegment { Point = coords[i] });
        var lineGeo = new PathGeometry();
        lineGeo.Figures.Add(lineFig);

        _canvas.Children.Add(new PathShape
        {
            Data = lineGeo,
            Stroke = new SolidColorBrush(UiHelpers.TealColor),
            StrokeThickness = 2.8,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });

        // X axis date ticks
        var step = Math.Max(1, (int)Math.Ceiling(_points.Length / 7.0));
        for (var i = 0; i < _points.Length; i += step)
        {
            var text = new TextBlock
            {
                Text = UiHelpers.FormatShortDate(_reportDay, i, _points.Length, _endsYesterday),
                FontSize = 11,
                Foreground = axisBrush
            };
            Canvas.SetLeft(text, Math.Max(0, coords[i].X - 18));
            Canvas.SetTop(text, topPad + plotH + 6);
            _canvas.Children.Add(text);
        }

        // Re-add hover overlays on top
        _canvas.Children.Add(_hoverLine);
        _canvas.Children.Add(_hoverDot);
        _canvas.Children.Add(_tooltip);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var w = _canvas.ActualWidth;
        var h = _canvas.ActualHeight;
        if (w < 40 || h < 40 || _points.Length == 0) return;

        const double topPad = 12;
        const double bottomPad = 24;
        const double rightPad = 56;
        const double leftPad = 8;

        var plotW = Math.Max(10, w - leftPad - rightPad);
        var plotH = Math.Max(10, h - topPad - bottomPad);
        var maxVal = Math.Max(0.01, _points.Max() * 1.12);

        var pos = e.GetCurrentPoint(_canvas).Position;
        var ratio = Math.Clamp((pos.X - leftPad) / plotW, 0, 1);
        var index = _points.Length == 1 ? 0 : (int)Math.Round(ratio * (_points.Length - 1));
        index = Math.Clamp(index, 0, _points.Length - 1);

        var x = _points.Length == 1
            ? leftPad + plotW / 2
            : leftPad + plotW * index / (_points.Length - 1);
        var y = topPad + plotH * (1 - Math.Max(0, _points[index]) / maxVal);

        _hoverLine.X1 = _hoverLine.X2 = x;
        _hoverLine.Y1 = topPad;
        _hoverLine.Y2 = topPad + plotH;
        _hoverLine.Visibility = Visibility.Visible;

        Canvas.SetLeft(_hoverDot, x - 5);
        Canvas.SetTop(_hoverDot, y - 5);
        _hoverDot.Visibility = Visibility.Visible;

        var dateLabel = UiHelpers.FormatShortDate(_reportDay, index, _points.Length, _endsYesterday);
        _tooltipText.Text = $"{dateLabel} · {_currency} {_points[index]:N2}";
        _tooltip.Visibility = Visibility.Visible;
        var tipX = Math.Clamp(x - 60, leftPad, Math.Max(leftPad, leftPad + plotW - 140));
        Canvas.SetLeft(_tooltip, tipX);
        Canvas.SetTop(_tooltip, Math.Max(0, y - 34));
    }
}

/// <summary>
/// Dual 7-day sparkline comparing last 7 full days (teal) with previous 7 days (muted).
/// </summary>
public sealed class SparklineControl : UserControl
{
    public SparklineControl(double?[][] series, int metricIndex, double width = 92, double height = 44)
    {
        var canvas = new Canvas { Width = width, Height = height };
        canvas.Loaded += (_, _) =>
        {
            canvas.Children.Clear();
            var values = series.Select(d => metricIndex < d.Length ? d[metricIndex] : null).ToArray();
            var maxVal = values.Where(v => v.HasValue).Select(v => v!.Value).DefaultIfEmpty(0).Max();
            var minVal = values.Where(v => v.HasValue).Select(v => v!.Value).DefaultIfEmpty(0).Min();
            var span = Math.Max(0.001, maxVal - minVal);

            void DrawWeek(int offset, Color color, double thickness)
            {
                var fig = new PathFigure { IsClosed = false };
                var started = false;
                for (var day = 0; day < 7; day++)
                {
                    var idx = offset + day;
                    if (idx >= values.Length || values[idx] is not double v) continue;
                    var x = width * day / 6.0;
                    var y = height - 4 - (height - 8) * ((v - minVal) / span);
                    if (!started)
                    {
                        fig.StartPoint = new Point(x, y);
                        started = true;
                    }
                    else
                    {
                        fig.Segments.Add(new LineSegment { Point = new Point(x, y) });
                    }
                }
                if (!started) return;
                var geo = new PathGeometry();
                geo.Figures.Add(fig);
                canvas.Children.Add(new PathShape
                {
                    Data = geo,
                    Stroke = new SolidColorBrush(color),
                    StrokeThickness = thickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
            }

            // First 7 entries in series are older week, next 7 are most recent week.
            DrawWeek(0, Color.FromArgb(110, 140, 150, 165), 1.6);
            DrawWeek(7, UiHelpers.TealColor, 2.2);
        };
        Content = canvas;
    }
}
