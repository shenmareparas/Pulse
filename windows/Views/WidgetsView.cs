using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Controls;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.Foundation;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace Pulse.Views;

public static class WidgetsView
{
    private static readonly string[] TemplateOrder =
        ["Overview", "Minimal", "Glass", "Top Apps", "Analytics", "Goals", "OLED", "Custom"];

    private static readonly Dictionary<string, (Color Start, Color End)> TemplateGradients = new()
    {
        ["Overview"] = (Color.FromArgb(255, 22, 78, 128), Color.FromArgb(255, 22, 184, 145)),
        ["Minimal"] = (Color.FromArgb(255, 36, 98, 114), Color.FromArgb(255, 96, 190, 200)),
        ["Glass"] = (Color.FromArgb(255, 42, 68, 138), Color.FromArgb(255, 110, 178, 228)),
        ["Top Apps"] = (Color.FromArgb(255, 18, 96, 86), Color.FromArgb(255, 74, 214, 160)),
        ["Analytics"] = (Color.FromArgb(255, 72, 48, 132), Color.FromArgb(255, 148, 112, 232)),
        ["Goals"] = (Color.FromArgb(255, 148, 74, 28), Color.FromArgb(255, 240, 152, 82)),
        ["OLED"] = (Color.FromArgb(255, 18, 32, 58), Color.FromArgb(255, 42, 92, 136)),
        ["Custom"] = (Color.FromArgb(255, 44, 62, 102), Color.FromArgb(255, 92, 128, 186))
    };

    public static UIElement Build(MainViewModel vm, MainWindow host)
    {
        var root = new StackPanel
        {
            Spacing = 18,
            Margin = new Thickness(28, 6, 28, 32),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        if (vm.Widgets.Count > 0)
        {
            root.Children.Add(UiHelpers.HeadingText("Saved widgets", 20));
            var savedGrid = new VariableSizedWrapGrid
            {
                Orientation = Orientation.Horizontal,
                ItemWidth = 300,
                ItemHeight = 264,
                MaximumRowsOrColumns = 4
            };

            for (var i = 0; i < vm.Widgets.Count; i++)
            {
                var idx = i;
                var item = vm.Widgets[i];
                savedGrid.Children.Add(BuildSavedCard(vm, host, item, idx));
            }
            root.Children.Add(savedGrid);
        }

        root.Children.Add(UiHelpers.HeadingText("Templates", 20));
        var templateGrid = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal,
            ItemWidth = 300,
            ItemHeight = 256,
            MaximumRowsOrColumns = 4
        };

        foreach (var name in TemplateOrder)
        {
            if (!vm.Spec.Templates.ContainsKey(name)) continue;
            var draft = WidgetConfigHelper.CreateTemplate(vm.Spec, name, vm.Config);
            templateGrid.Children.Add(BuildTemplateCard(vm, draft, name));
        }
        root.Children.Add(templateGrid);

        return new ScrollViewer
        {
            Content = root,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
    }

    private static FrameworkElement BuildSavedCard(MainViewModel vm, MainWindow host, SavedWidget item, int index)
    {
        var container = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 16, 16), Width = 280 };

        var displayConfig = vm.WithSettingsCurrency(item.Config);
        var hasMatchingSnapshot = item.Report.Trend.Length > 0 &&
            (item.Report.Earnings == "••••" ||
             item.Report.Earnings.StartsWith(vm.SettingsCurrency + " ", StringComparison.Ordinal));
        var thumbBtn = new Button
        {
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = BuildThumbnail(displayConfig, hasMatchingSnapshot ? item.Report : vm.DashboardReport)
        };
        thumbBtn.Click += (_, _) => vm.BeginEdit(WidgetConfigHelper.CloneConfig(item.Config), index);
        ToolTipService.SetToolTip(thumbBtn, "Edit widget");
        container.Children.Add(thumbBtn);

        var footer = new Grid { ColumnSpacing = 8 };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        footer.Children.Add(new TextBlock
        {
            Text = item.Config.GetValueOrDefault("Name", "Widget"),
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });

        var editBtn = new Button { Content = "Edit", Padding = new Thickness(12, 4, 12, 4) };
        editBtn.Click += (_, _) => vm.BeginEdit(WidgetConfigHelper.CloneConfig(item.Config), index);
        Grid.SetColumn(editBtn, 1);
        footer.Children.Add(editBtn);

        var menu = new MenuFlyout();
        var openFloat = new MenuFlyoutItem { Text = "Pin to desktop", Icon = new FontIcon { Glyph = "\uE718" } };
        openFloat.Click += (_, _) => host.OpenFloatingWidget(index);
        menu.Items.Add(openFloat);

        var openDash = new MenuFlyoutItem { Text = "Open dashboard", Icon = new FontIcon { Glyph = "\uE80F" } };
        openDash.Click += (_, _) => vm.OpenWidgetDashboard(index);
        menu.Items.Add(openDash);

        var duplicate = new MenuFlyoutItem { Text = "Duplicate", Icon = new FontIcon { Glyph = "\uE8C8" } };
        duplicate.Click += (_, _) =>
        {
            var copy = WidgetConfigHelper.CloneConfig(item.Config);
            copy["Name"] = copy.GetValueOrDefault("Name", "Widget") + " copy";
            vm.BeginEdit(copy, null);
        };
        menu.Items.Add(duplicate);

        var export = new MenuFlyoutItem { Text = "Export…", Icon = new FontIcon { Glyph = "\uEDE1" } };
        export.Click += async (_, _) => await ExportAsync(item.Config, host);
        menu.Items.Add(export);

        menu.Items.Add(new MenuFlyoutSeparator());
        var delete = new MenuFlyoutItem { Text = "Delete", Icon = new FontIcon { Glyph = "\uE74D" } };
        delete.Click += (_, _) => vm.DeleteWidget(index);
        menu.Items.Add(delete);

        var moreBtn = new Button
        {
            Content = new FontIcon { Glyph = "\uE712", FontSize = 14 },
            Flyout = menu,
            Padding = new Thickness(8, 5, 8, 5)
        };
        ToolTipService.SetToolTip(moreBtn, "Widget actions");
        Grid.SetColumn(moreBtn, 2);
        footer.Children.Add(moreBtn);

        container.Children.Add(footer);
        return container;
    }

    private static FrameworkElement BuildTemplateCard(MainViewModel vm, Dictionary<string, string> draft, string name)
    {
        var container = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 16, 16), Width = 280 };

        var btn = new Button
        {
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Children =
                {
                    BuildThumbnail(draft, vm.DashboardReport),
                    new Grid
                    {
                        ColumnDefinitions =
                        {
                            new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
                            new ColumnDefinition { Width = GridLength.Auto }
                        },
                        Children =
                        {
                            new TextBlock { Text = name, FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center }
                        }
                    }
                }
            }
        };
        if (btn.Content is StackPanel sp && sp.Children[1] is Grid row)
        {
            var plus = new FontIcon { Glyph = "\uE710", FontSize = 14, Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray) };
            Grid.SetColumn(plus, 1);
            row.Children.Add(plus);
        }
        btn.Click += (_, _) => vm.BeginEdit(WidgetConfigHelper.CloneConfig(draft), null);
        ToolTipService.SetToolTip(btn, $"Create {name} widget");
        container.Children.Add(btn);
        return container;
    }

    private static Border BuildThumbnail(Dictionary<string, string> config, Report report)
    {
        var template = config.GetValueOrDefault("Template", "Overview");
        var (start, end) = TemplateGradients.GetValueOrDefault(template, TemplateGradients["Custom"]);

        var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        bg.GradientStops.Add(new GradientStop { Color = start, Offset = 0 });
        bg.GradientStops.Add(new GradientStop { Color = end, Offset = 1 });

        var family = config.GetValueOrDefault("Family", "Medium");
        var width = family == "Small" ? 170.0 : 360.0;
        var height = family == "Large" ? 364.0 : 170.0;
        var scale = height > 200 ? 0.44 : 0.64;

        UIElement inner;
        if (string.IsNullOrWhiteSpace(config.GetValueOrDefault("Parts", "")))
        {
            inner = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new FontIcon { Glyph = "\uE710", FontSize = 15, Foreground = new SolidColorBrush(Colors.White) },
                    new TextBlock { Text = "Start from scratch", Foreground = new SolidColorBrush(Colors.White), FontWeight = FontWeights.Medium }
                }
            };
        }
        else
        {
            var card = new WidgetCardControl(config, report, new Size(width, height), forceDark: true);
            inner = new Viewbox
            {
                Width = width * scale,
                Height = height * scale,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = card
            };
        }

        return new Border
        {
            Height = 196,
            Width = 280,
            CornerRadius = new CornerRadius(18),
            Background = bg,
            Child = inner
        };
    }

    public static async Task ImportAsync(MainViewModel vm, MainWindow host)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".json");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(host));
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        try
        {
            var json = await File.ReadAllTextAsync(file.Path);
            var sanitized = WidgetConfigHelper.SanitizeImport(vm.Spec, json);
            if (sanitized is null)
            {
                vm.SetStatusNotice("Invalid widget file");
                return;
            }
            vm.BeginEdit(sanitized, null);
        }
        catch
        {
            vm.SetStatusNotice("Could not read widget file");
        }
    }

    private static async Task ExportAsync(Dictionary<string, string> config, MainWindow host)
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName = string.IsNullOrWhiteSpace(config.GetValueOrDefault("Name", ""))
                ? "Pulse"
                : config["Name"]
        };
        picker.FileTypeChoices.Add("JSON", [".json"]);
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(host));
        var file = await picker.PickSaveFileAsync();
        if (file is null) return;

        await File.WriteAllTextAsync(file.Path, WidgetConfigHelper.SerializeConfig(config));
    }
}
