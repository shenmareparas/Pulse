using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.UI;

namespace Pulse.Controls;

/// <summary>
/// Shared Publisher and App filter bar across Overview, Apps, and Reports.
/// Changing publisher resets App selection to All.
/// </summary>
public sealed class FilterBarControl : UserControl
{
    public FilterBarControl(MainViewModel vm)
    {
        var report = vm.CurrentReport;
        var currentAccount = vm.Config.GetValueOrDefault("Account", "All");
        var currentApp = vm.Config.GetValueOrDefault("App", "All");

        var root = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };

        var pillContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        pillContent.Children.Add(CreateFilterButton(
            "Publisher",
            "\uE716",
            currentAccount,
            ["All", .. report.Publishers],
            id => WidgetConfigHelper.FormatPublisherLabel(id, report, vm.IsPrivacyOn),
            selected => vm.SetConfigValue("Account", selected)));

        pillContent.Children.Add(new Border
        {
            Width = 1,
            Height = 20,
            Background = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(40, 255, 255, 255)),
            VerticalAlignment = VerticalAlignment.Center
        });

        var sortedApps = report.Apps.Keys.OrderBy(k => report.Apps[k], StringComparer.CurrentCultureIgnoreCase).ToArray();
        pillContent.Children.Add(CreateFilterButton(
            "App",
            "\uE71D",
            currentApp,
            ["All", .. sortedApps],
            id => WidgetConfigHelper.FormatAppLabel(id, report),
            selected => vm.SetConfigValue("App", selected)));

        var pill = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(4),
            Background = UiHelpers.ThemeBrush("PulseFilterPillBg", Color.FromArgb(170, 43, 47, 56)),
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = pillContent
        };
        root.Children.Add(pill);

        if (currentAccount != "All" || currentApp != "All")
        {
            var clearBtn = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 6, 10, 6),
                VerticalAlignment = VerticalAlignment.Center,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE711", FontSize = 11, Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray) },
                        new TextBlock { Text = "Clear filters", FontSize = 13, Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray) }
                    }
                }
            };
            clearBtn.Click += (_, _) => vm.ClearFilters();
            ToolTipService.SetToolTip(clearBtn, "Show all publishers and apps");
            AutomationProperties.SetName(clearBtn, "Clear filters");
            root.Children.Add(clearBtn);
        }

        Content = root;
    }

    private static Button CreateFilterButton(
        string ariaName,
        string iconGlyph,
        string currentValue,
        string[] items,
        Func<string, string> labelFor,
        Action<string> onSelect)
    {
        var isActive = currentValue != "All";
        var currentLabel = labelFor(currentValue);

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(new FontIcon
        {
            Glyph = iconGlyph,
            FontSize = 13,
            Foreground = isActive
                ? new SolidColorBrush(UiHelpers.TealColor)
                : UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(new TextBlock
        {
            Text = currentLabel,
            FontSize = 13,
            FontWeight = FontWeights.Medium,
            MaxWidth = 220,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        row.Children.Add(new FontIcon
        {
            Glyph = "\uE70D",
            FontSize = 10,
            Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
            VerticalAlignment = VerticalAlignment.Center
        });

        var flyout = new MenuFlyout();
        foreach (var id in items)
        {
            var text = labelFor(id);
            var item = new ToggleMenuFlyoutItem
            {
                Text = text,
                IsChecked = id == currentValue
            };
            var captured = id;
            item.Click += (_, _) => onSelect(captured);
            flyout.Items.Add(item);
        }

        var btn = new Button
        {
            Content = row,
            Flyout = flyout,
            Height = 32,
            Padding = new Thickness(12, 0, 12, 0),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(0),
            Background = isActive
                ? UiHelpers.ThemeBrush("PulseFilterActiveBg", Color.FromArgb(48, 22, 184, 145))
                : new SolidColorBrush(Colors.Transparent)
        };
        ToolTipService.SetToolTip(btn, currentLabel);
        AutomationProperties.SetName(btn, ariaName);
        AutomationProperties.SetHelpText(btn, currentLabel);
        return btn;
    }
}
