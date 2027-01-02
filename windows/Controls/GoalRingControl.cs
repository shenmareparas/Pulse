using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using PathShape = Microsoft.UI.Xaml.Shapes.Path;

namespace Pulse.Controls;

/// <summary>
/// Circular arc progress ring matching the macOS Overview goal card.
/// </summary>
public sealed class GoalRingControl : UserControl
{
    public GoalRingControl(string cycle, double progress, string currency, string target, Action onEditGoal)
    {
        var clamped = Math.Clamp(progress, 0, 1);
        var root = new StackPanel
        {
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        root.Children.Add(new TextBlock
        {
            Text = $"{cycle} goal",
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center
        });

        const double size = 124;
        const double stroke = 12;
        const double radius = (size - stroke) / 2;
        var center = new Point(size / 2, size / 2);

        var ringGrid = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center };

        // Track ring
        ringGrid.Children.Add(new Ellipse
        {
            Width = size - stroke,
            Height = size - stroke,
            Stroke = new SolidColorBrush(Color.FromArgb(40, 22, 184, 145)),
            StrokeThickness = stroke,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        // Progress arc
        if (clamped > 0.005)
        {
            var angle = Math.Min(clamped * 360.0, 359.9);
            var start = new Point(center.X, center.Y - radius);
            var rad = (angle - 90.0) * Math.PI / 180.0;
            var end = new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));

            var fig = new PathFigure { StartPoint = start, IsClosed = false };
            fig.Segments.Add(new ArcSegment
            {
                Point = end,
                Size = new Size(radius, radius),
                IsLargeArc = angle > 180.0,
                SweepDirection = SweepDirection.Clockwise
            });
            var geo = new PathGeometry();
            geo.Figures.Add(fig);

            ringGrid.Children.Add(new PathShape
            {
                Data = geo,
                Stroke = new SolidColorBrush(UiHelpers.TealColor),
                StrokeThickness = stroke,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        ringGrid.Children.Add(new TextBlock
        {
            Text = $"{Math.Round(progress * 100)}%",
            FontSize = 24,
            FontWeight = FontWeights.Bold,
            FontFamily = UiHelpers.FontFor("Default"),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });

        root.Children.Add(ringGrid);

        root.Children.Add(new TextBlock
        {
            Text = $"Target {currency} {target}",
            FontSize = 13,
            Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
            HorizontalAlignment = HorizontalAlignment.Center
        });

        var editLink = new HyperlinkButton
        {
            Content = "Edit goal",
            HorizontalAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(4, 0, 4, 0)
        };
        editLink.Click += (_, _) => onEditGoal();
        root.Children.Add(editLink);

        Content = UiHelpers.CreatePanel(root, padding: 18);
        MinWidth = 200;
    }
}
