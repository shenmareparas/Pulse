using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Controls;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.Foundation;
using Windows.UI;

namespace Pulse.Views;

/// <summary>
/// Split-pane widget editor with live preview (left) and Layout/Style/Data inspector (right).
/// Keeps all edits in a draft until Done; Cancel discards; Reset prompts confirmation.
/// </summary>
public sealed class WidgetEditorView : UserControl
{
    private readonly MainViewModel _vm;
    private readonly MainWindow _host;
    private string _tab = "Layout";

    private readonly TextBlock _headerTitle;
    private readonly Button _doneButton;
    private readonly Border _previewHost;
    private readonly StackPanel _previewContainer;
    private readonly InfoBar _clippingWarning;
    private readonly TextBlock _statusText;
    private readonly ProgressRing _busyRing;
    private readonly Button _themeToggle;
    private readonly StackPanel _familyBar;
    private readonly StackPanel _inspectorBody;
    private readonly StackPanel _tabBar;
    private readonly TextBox _nameBox;
    private readonly TextBlock _templateLabel;
    private bool _suppressNameEvent;

    private static readonly Dictionary<string, string> ComponentGlyphs = new()
    {
        ["Earnings"] = "\uE8C7",
        ["Growth"] = "\uE74A",
        ["Chart"] = "\uE9D2",
        ["Top apps"] = "\uE71D",
        ["Goal"] = "\uE735",
        ["Metrics"] = "\uE9D9"
    };

    public WidgetEditorView(MainViewModel vm, MainWindow host)
    {
        _vm = vm;
        _host = host;

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Top toolbar
        var topBar = new Grid
        {
            Padding = new Thickness(20, 10, 20, 10),
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var cancelBtn = new Button { Content = "Cancel" };
        cancelBtn.Click += (_, _) => _vm.FinishEdit(save: false);
        topBar.Children.Add(cancelBtn);

        _headerTitle = new TextBlock
        {
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_headerTitle, 1);
        topBar.Children.Add(_headerTitle);

        _doneButton = new Button
        {
            Content = "Done",
            Background = new SolidColorBrush(UiHelpers.TealColor),
            Foreground = new SolidColorBrush(Colors.White),
            Padding = new Thickness(18, 6, 18, 6)
        };
        _doneButton.Click += (_, _) => _vm.FinishEdit(save: true);
        Grid.SetColumn(_doneButton, 2);
        topBar.Children.Add(_doneButton);

        root.Children.Add(topBar);

        // Split body: Preview Canvas (left) | Inspector (right)
        var split = new Grid();
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(410) });

        // Preview Canvas
        _previewHost = new Border();
        var canvasGrid = new Grid { Padding = new Thickness(24), RowSpacing = 14 };
        canvasGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        canvasGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        canvasGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        canvasGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var canvasHeader = new Grid();
        canvasHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        canvasHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        canvasHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(new TextBlock { Text = "Live preview", FontSize = 15, FontWeight = FontWeights.SemiBold });
        _busyRing = new ProgressRing { Width = 14, Height = 14, IsActive = false };
        titleStack.Children.Add(_busyRing);
        canvasHeader.Children.Add(titleStack);

        _themeToggle = new Button
        {
            CornerRadius = new CornerRadius(18),
            Width = 36,
            Height = 36,
            Padding = new Thickness(0)
        };
        _themeToggle.Click += (_, _) =>
        {
            _vm.PreviewDark = !_vm.PreviewDark;
            Refresh();
        };
        ToolTipService.SetToolTip(_themeToggle, "Switch preview appearance");
        Grid.SetColumn(_themeToggle, 2);
        canvasHeader.Children.Add(_themeToggle);
        canvasGrid.Children.Add(canvasHeader);

        _previewContainer = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 12
        };
        Grid.SetRow(_previewContainer, 1);
        canvasGrid.Children.Add(_previewContainer);

        var warnings = new StackPanel { Spacing = 8 };
        _statusText = new TextBlock { FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        _clippingWarning = new InfoBar
        {
            Severity = InfoBarSeverity.Warning,
            IsClosable = false,
            IsOpen = false,
            Message = "Content is clipped. Try a larger size or compact density."
        };
        warnings.Children.Add(_statusText);
        warnings.Children.Add(_clippingWarning);
        Grid.SetRow(warnings, 2);
        canvasGrid.Children.Add(warnings);

        _familyBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, HorizontalAlignment = HorizontalAlignment.Center };
        var familyPill = new Border
        {
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(4),
            Background = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = _familyBar
        };
        Grid.SetRow(familyPill, 3);
        canvasGrid.Children.Add(familyPill);

        _previewHost.Child = canvasGrid;
        split.Children.Add(_previewHost);

        // Right Inspector Panel
        var inspector = new Grid
        {
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(1, 0, 0, 0)
        };
        inspector.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        inspector.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        inspector.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var inspectorTop = new StackPanel { Spacing = 14, Padding = new Thickness(20, 18, 20, 12) };
        _nameBox = new TextBox { Header = "Widget name", PlaceholderText = "Enter a name" };
        _nameBox.TextChanged += (_, _) =>
        {
            if (_suppressNameEvent) return;
            _vm.Config["Name"] = _nameBox.Text;
            UpdateDoneEnabled();
        };
        inspectorTop.Children.Add(_nameBox);

        _tabBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        inspectorTop.Children.Add(_tabBar);
        inspector.Children.Add(inspectorTop);

        _inspectorBody = new StackPanel { Spacing = 16, Padding = new Thickness(20, 6, 20, 20) };
        var scroll = new ScrollViewer
        {
            Content = _inspectorBody,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        Grid.SetRow(scroll, 1);
        inspector.Children.Add(scroll);

        var footer = new Grid
        {
            Padding = new Thickness(20, 12, 20, 14),
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(0, 1, 0, 0)
        };
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var resetBtn = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children =
                {
                    new FontIcon { Glyph = "\uE72C", FontSize = 12 },
                    new TextBlock { Text = "Reset template" }
                }
            }
        };
        resetBtn.Click += async (_, _) => await ConfirmResetAsync();
        footer.Children.Add(resetBtn);

        _templateLabel = UiHelpers.SecondaryText("", 13);
        _templateLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_templateLabel, 2);
        footer.Children.Add(_templateLabel);
        Grid.SetRow(footer, 2);
        inspector.Children.Add(footer);

        Grid.SetColumn(inspector, 1);
        split.Children.Add(inspector);

        Grid.SetRow(split, 1);
        root.Children.Add(split);
        Content = root;

        Refresh();
    }

    public void Refresh()
    {
        var config = _vm.Config;
        _headerTitle.Text = _vm.EditingIndex is null ? "New widget" : "Edit widget";
        _templateLabel.Text = config.GetValueOrDefault("Template", "Overview");
        _busyRing.IsActive = _vm.IsBusy;

        _suppressNameEvent = true;
        var targetName = config.GetValueOrDefault("Name", "");
        if (_nameBox.Text != targetName) _nameBox.Text = targetName;
        _suppressNameEvent = false;

        UpdateDoneEnabled();
        RenderPreview();
        BuildTabs();
        BuildInspector();
    }

    private void UpdateDoneEnabled()
    {
        var hasParts = !string.IsNullOrWhiteSpace(_vm.DraftComponents.Parts);
        var hasName = !string.IsNullOrWhiteSpace(_vm.Config.GetValueOrDefault("Name", ""));
        _doneButton.IsEnabled = hasParts && hasName && !_vm.IsBusy;
    }

    private void RenderPreview()
    {
        var dark = _vm.PreviewDark;
        var bg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        if (dark)
        {
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 16, 25, 53), Offset = 0 });
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 33, 70, 120), Offset = 0.55 });
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 19, 117, 120), Offset = 1 });
        }
        else
        {
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 221, 234, 255), Offset = 0 });
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 156, 201, 244), Offset = 0.55 });
            bg.GradientStops.Add(new GradientStop { Color = Color.FromArgb(255, 134, 233, 217), Offset = 1 });
        }
        _previewHost.Background = bg;
        _previewHost.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;
        _themeToggle.Content = new FontIcon { Glyph = dark ? "\uE706" : "\uE708", FontSize = 15 };

        _previewContainer.Children.Clear();
        var family = _vm.Config.GetValueOrDefault("Family", "Medium");
        var width = family == "Small" ? 170.0 : 360.0;
        var height = family == "Large" ? 364.0 : 170.0;

        if (string.IsNullOrWhiteSpace(_vm.DraftComponents.Parts))
        {
            _previewContainer.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 12, 18, 12),
                Background = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0)),
                Child = new TextBlock { Text = "Enable a component to begin", Foreground = new SolidColorBrush(Colors.White) }
            });
            _clippingWarning.IsOpen = false;
        }
        else
        {
            var card = new WidgetCardControl(_vm.Config, _vm.DashboardReport, new Size(width, height), forceDark: dark);
            _previewContainer.Children.Add(card);
            _clippingWarning.IsOpen = card.MeasuredUnclippedHeight > height + 1;
        }

        var status = _vm.DashboardReport.Status;
        if (status.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("unavailable", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("No cached", StringComparison.OrdinalIgnoreCase))
        {
            _statusText.Text = status;
            _statusText.Visibility = Visibility.Visible;
        }
        else
        {
            _statusText.Visibility = Visibility.Collapsed;
        }

        _familyBar.Children.Clear();
        foreach (var option in WidgetConfigHelper.Families)
        {
            var selected = family == option;
            var btn = new Button
            {
                Content = option,
                Width = 92,
                Height = 32,
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(selected
                    ? Color.FromArgb(85, 255, 255, 255)
                    : Colors.Transparent),
                Foreground = new SolidColorBrush(dark ? Colors.White : Colors.Black)
            };
            var captured = option;
            btn.Click += (_, _) => _vm.SetConfigValue("Family", captured);
            _familyBar.Children.Add(btn);
        }
    }

    private void BuildTabs()
    {
        _tabBar.Children.Clear();
        foreach (var tab in new[] { "Layout", "Style", "Data" })
        {
            var selected = _tab == tab;
            var btn = new Button
            {
                Content = tab,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(22, 6, 22, 6),
                BorderThickness = new Thickness(selected ? 1 : 0),
                Background = selected
                    ? UiHelpers.ThemeBrush("PulseFilterActiveBg", Color.FromArgb(48, 22, 184, 145))
                    : new SolidColorBrush(Colors.Transparent)
            };
            var captured = tab;
            btn.Click += (_, _) =>
            {
                _tab = captured;
                BuildTabs();
                BuildInspector();
            };
            _tabBar.Children.Add(btn);
        }
    }

    private void BuildInspector()
    {
        _inspectorBody.Children.Clear();
        switch (_tab)
        {
            case "Style":
                BuildStyleTab();
                break;
            case "Data":
                BuildDataTab();
                break;
            default:
                BuildLayoutTab();
                break;
        }
    }

    private void BuildLayoutTab()
    {
        _inspectorBody.Children.Add(SectionTitle("Components"));
        var compPanel = new StackPanel { Spacing = 6 };
        var components = _vm.DraftComponents;

        // Keep row identity & position strictly stable when toggling visibility.
        foreach (var name in components.Rows)
        {
            var visible = components.IsEnabled(name);
            var row = new Grid { ColumnSpacing = 8, MinHeight = 36 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(new FontIcon
            {
                Glyph = ComponentGlyphs.GetValueOrDefault(name, "\uE71D"),
                FontSize = 14,
                Foreground = visible
                    ? new SolidColorBrush(UiHelpers.TealColor)
                    : UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
            });

            var label = new TextBlock
            {
                Text = name,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = visible
                    ? UiHelpers.ThemeBrush("TextFillColorPrimaryBrush", Colors.White)
                    : UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
            };
            Grid.SetColumn(label, 1);
            row.Children.Add(label);

            var upBtn = new Button
            {
                Content = new FontIcon { Glyph = "\uE70E", FontSize = 11 },
                IsEnabled = components.Neighbor(name, -1) is not null,
                Padding = new Thickness(6, 4, 6, 4)
            };
            var capturedName = name;
            upBtn.Click += (_, _) => _vm.UpdateDraftComponents(c => c.Move(capturedName, -1));
            ToolTipService.SetToolTip(upBtn, $"Move {name} up");
            AutomationProperties.SetName(upBtn, $"Move {name} up");
            Grid.SetColumn(upBtn, 2);
            row.Children.Add(upBtn);

            var downBtn = new Button
            {
                Content = new FontIcon { Glyph = "\uE70D", FontSize = 11 },
                IsEnabled = components.Neighbor(name, 1) is not null,
                Padding = new Thickness(6, 4, 6, 4)
            };
            downBtn.Click += (_, _) => _vm.UpdateDraftComponents(c => c.Move(capturedName, 1));
            ToolTipService.SetToolTip(downBtn, $"Move {name} down");
            AutomationProperties.SetName(downBtn, $"Move {name} down");
            Grid.SetColumn(downBtn, 3);
            row.Children.Add(downBtn);

            var toggle = new ToggleSwitch
            {
                IsOn = visible,
                OnContent = "",
                OffContent = "",
                MinWidth = 44
            };
            toggle.Toggled += (_, _) =>
            {
                if (toggle.IsOn != _vm.DraftComponents.IsEnabled(capturedName))
                {
                    _vm.UpdateDraftComponents(c => c.SetEnabled(capturedName, toggle.IsOn));
                }
            };
            AutomationProperties.SetName(toggle, name);
            Grid.SetColumn(toggle, 4);
            row.Children.Add(toggle);

            compPanel.Children.Add(row);
        }
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(compPanel, padding: 14, radius: 14));

        _inspectorBody.Children.Add(SectionTitle("Arrangement"));
        var arrPanel = new StackPanel { Spacing = 10 };
        arrPanel.Children.Add(SegmentedRow("Alignment"));
        arrPanel.Children.Add(SegmentedRow("Density"));
        arrPanel.Children.Add(SegmentedRow("Spacing", ["4", "8", "12"]));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(arrPanel, padding: 14, radius: 14));
    }

    private void BuildStyleTab()
    {
        _inspectorBody.Children.Add(SectionTitle("Background"));
        var bgPanel = new StackPanel { Spacing = 12 };
        var bgChoices = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var bgName in WidgetConfigHelper.OptionsFor(_vm.Spec, "Background"))
        {
            var selected = _vm.Config.GetValueOrDefault("Background", "System") == bgName;
            var btn = new Button
            {
                Content = bgName,
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(selected ? 2 : 1),
                BorderBrush = new SolidColorBrush(selected ? UiHelpers.TealColor : Color.FromArgb(40, 255, 255, 255))
            };
            var captured = bgName;
            btn.Click += (_, _) => _vm.SetConfigValue("Background", captured);
            bgChoices.Children.Add(btn);
        }
        bgPanel.Children.Add(new ScrollViewer { Content = bgChoices, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled });

        if (_vm.Config.GetValueOrDefault("Background", "System") is "Solid" or "Gradient")
        {
            bgPanel.Children.Add(SwatchRow("Surface"));
        }
        bgPanel.Children.Add(SwatchRow("Accent"));
        bgPanel.Children.Add(SwatchRow("Text"));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(bgPanel, padding: 14, radius: 14));

        _inspectorBody.Children.Add(SectionTitle("Earnings"));
        var typePanel = new StackPanel { Spacing = 10 };
        typePanel.Children.Add(SegmentedRow("Font"));
        typePanel.Children.Add(SegmentedRow("Weight"));
        typePanel.Children.Add(SegmentedRow("Size", ["24", "32", "40", "48"]));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(typePanel, padding: 14, radius: 14));

        if (_vm.DraftComponents.IsEnabled("Chart"))
        {
            _inspectorBody.Children.Add(SectionTitle("Chart"));
            var chartPanel = new StackPanel { Spacing = 10 };
            chartPanel.Children.Add(SegmentedRow("Type"));
            if (_vm.Config.GetValueOrDefault("Type", "Line") == "Line")
            {
                chartPanel.Children.Add(SegmentedRow("Thickness", ["1", "3", "5"]));
                chartPanel.Children.Add(ToggleRow("Fill", "Shade below line"));
            }
            chartPanel.Children.Add(ToggleRow("Labels", "Show axis values"));
            chartPanel.Children.Add(SwatchRow("Chart color"));
            _inspectorBody.Children.Add(UiHelpers.CreatePanel(chartPanel, padding: 14, radius: 14));
        }

        if (_vm.DraftComponents.IsEnabled("Growth"))
        {
            _inspectorBody.Children.Add(SectionTitle("Growth"));
            var gPanel = new StackPanel { Spacing = 10 };
            gPanel.Children.Add(SwatchRow("Gain"));
            gPanel.Children.Add(SwatchRow("Loss"));
            _inspectorBody.Children.Add(UiHelpers.CreatePanel(gPanel, padding: 14, radius: 14));
        }

        if (_vm.DraftComponents.IsEnabled("Goal"))
        {
            _inspectorBody.Children.Add(SectionTitle("Goal"));
            _inspectorBody.Children.Add(UiHelpers.CreatePanel(SwatchRow("Goal color"), padding: 14, radius: 14));
        }
    }

    private void BuildDataTab()
    {
        _inspectorBody.Children.Add(SectionTitle("Report"));
        var repPanel = new StackPanel { Spacing = 10 };
        repPanel.Children.Add(DropdownRow("Account", "Publisher"));
        repPanel.Children.Add(DropdownRow("App", "App"));
        repPanel.Children.Add(DropdownRow("Period", "Period"));
        repPanel.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children =
            {
                UiHelpers.SecondaryText("Currency", 12),
                new TextBlock
                {
                    Text = $"{_vm.SettingsCurrency} (from Settings)",
                    FontSize = 14,
                    Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
                }
            }
        });
        if (_vm.DraftComponents.IsEnabled("Growth")) repPanel.Children.Add(DropdownRow("Comparison", "Comparison"));
        if (_vm.DraftComponents.IsEnabled("Chart")) repPanel.Children.Add(DropdownRow("Trend window", "Trend window"));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(repPanel, padding: 14, radius: 14));

        _inspectorBody.Children.Add(SectionTitle("Numbers"));
        var numPanel = new StackPanel { Spacing = 10 };
        numPanel.Children.Add(SegmentedRow("Decimals", ["0", "1", "2", "3"]));
        numPanel.Children.Add(ToggleRow("Compact", "Abbreviate large numbers"));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(numPanel, padding: 14, radius: 14));

        if (_vm.DraftComponents.IsEnabled("Top apps"))
        {
            _inspectorBody.Children.Add(SectionTitle("Top apps"));
            var topPanel = new StackPanel { Spacing = 10 };
            topPanel.Children.Add(DropdownRow("Rank by", "Rank by"));
            topPanel.Children.Add(SegmentedRow("Count", ["1", "2", "3", "4", "5"]));
            topPanel.Children.Add(ToggleRow("Names", "Show app names"));
            _inspectorBody.Children.Add(UiHelpers.CreatePanel(topPanel, padding: 14, radius: 14));
        }

        if (_vm.DraftComponents.IsEnabled("Goal"))
        {
            _inspectorBody.Children.Add(SectionTitle("Goal"));
            var goalPanel = new StackPanel { Spacing = 10 };
            goalPanel.Children.Add(DropdownRow("Target", "Target"));
            goalPanel.Children.Add(SegmentedRow("Cycle"));
            _inspectorBody.Children.Add(UiHelpers.CreatePanel(goalPanel, padding: 14, radius: 14));
        }

        _inspectorBody.Children.Add(SectionTitle("Behavior"));
        var behPanel = new StackPanel { Spacing = 10 };
        behPanel.Children.Add(DropdownRow("Destination", "Open on click"));
        behPanel.Children.Add(DropdownRow("Refresh", "Refresh interval"));
        behPanel.Children.Add(ToggleRow("Privacy", "Hide amounts"));
        _inspectorBody.Children.Add(UiHelpers.CreatePanel(behPanel, padding: 14, radius: 14));
    }

    private static TextBlock SectionTitle(string text) => new()
    {
        Text = text,
        FontSize = 13.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
    };

    private StackPanel SegmentedRow(string key, string[]? customValues = null)
    {
        var values = customValues ?? WidgetConfigHelper.OptionsFor(_vm.Spec, key, _vm.DashboardReport);
        var current = _vm.Config.GetValueOrDefault(key, values.FirstOrDefault() ?? "");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var v in values)
        {
            var selected = v == current;
            var btn = new Button
            {
                Content = v,
                Padding = new Thickness(11, 4, 11, 4),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(selected ? 1 : 0),
                Background = selected
                    ? UiHelpers.ThemeBrush("PulseFilterActiveBg", Color.FromArgb(48, 22, 184, 145))
                    : new SolidColorBrush(Colors.Transparent)
            };
            var captured = v;
            btn.Click += (_, _) => _vm.SetConfigValue(key, captured);
            buttons.Children.Add(btn);
        }

        return new StackPanel
        {
            Spacing = 6,
            Children = { UiHelpers.SecondaryText(key, 12.5), buttons }
        };
    }

    private StackPanel SwatchRow(string key)
    {
        var values = WidgetConfigHelper.OptionsFor(_vm.Spec, key, _vm.DashboardReport);
        var current = _vm.Config.GetValueOrDefault(key, values.FirstOrDefault() ?? "");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var value in values)
        {
            var selected = value == current;
            var isHex = value.StartsWith('#');
            UIElement content = isHex
                ? new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = UiHelpers.HexBrush(value),
                    BorderBrush = new SolidColorBrush(selected ? Colors.White : Color.FromArgb(60, 255, 255, 255)),
                    BorderThickness = new Thickness(selected ? 2 : 1)
                }
                : new TextBlock { Text = value, FontSize = 11.5, FontWeight = FontWeights.SemiBold };

            var btn = new Button
            {
                Content = content,
                Padding = new Thickness(isHex ? 3 : 8, 3, isHex ? 3 : 8, 3),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(selected ? 2 : 0),
                BorderBrush = new SolidColorBrush(UiHelpers.TealColor),
                Background = new SolidColorBrush(Colors.Transparent)
            };
            var captured = value;
            btn.Click += (_, _) => _vm.SetConfigValue(key, captured);
            ToolTipService.SetToolTip(btn, value);
            AutomationProperties.SetName(btn, $"{key} {value}");
            row.Children.Add(btn);
        }

        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                UiHelpers.SecondaryText(key, 12.5),
                new ScrollViewer { Content = row, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }
            }
        };
    }

    private ComboBox DropdownRow(string key, string header)
    {
        var values = WidgetConfigHelper.OptionsFor(_vm.Spec, key, _vm.DashboardReport);
        string LabelFor(string v)
        {
            if (key == "Account") return WidgetConfigHelper.FormatPublisherLabel(v, _vm.DashboardReport, _vm.IsPrivacyOn);
            if (key == "App") return WidgetConfigHelper.FormatAppLabel(v, _vm.DashboardReport);
            if (key == "Refresh") return $"{v} min";
            return v;
        }

        var labels = values.Select(LabelFor).ToArray();
        var current = _vm.Config.GetValueOrDefault(key, values.FirstOrDefault() ?? "");
        var combo = new ComboBox
        {
            Header = header,
            ItemsSource = labels,
            SelectedIndex = Math.Max(0, Array.IndexOf(values, current)),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0 && combo.SelectedIndex < values.Length)
            {
                _vm.SetConfigValue(key, values[combo.SelectedIndex]);
            }
        };
        return combo;
    }

    private ToggleSwitch ToggleRow(string key, string label)
    {
        var isOn = _vm.Config.GetValueOrDefault(key, "Off") == "On";
        var toggle = new ToggleSwitch { Header = label, IsOn = isOn };
        toggle.Toggled += (_, _) =>
        {
            if (toggle.IsOn != (_vm.Config.GetValueOrDefault(key, "Off") == "On"))
            {
                _vm.SetConfigValue(key, toggle.IsOn ? "On" : "Off");
            }
        };
        return toggle;
    }

    private async Task ConfirmResetAsync()
    {
        var template = _vm.Config.GetValueOrDefault("Template", "Overview");
        var dialog = new ContentDialog
        {
            Title = $"Reset to the {template} template?",
            Content = "This replaces the current draft. Your saved widget stays unchanged until you click Done.",
            PrimaryButtonText = "Reset",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _host.Content.XamlRoot
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            _vm.LoadDraft(WidgetConfigHelper.CreateTemplate(_vm.Spec, template, _vm.Config));
        }
    }
}
