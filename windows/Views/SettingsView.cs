using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Core;
using Pulse.Services;
using Pulse.ViewModels;
using Windows.Storage.Pickers;
using Windows.UI;
using WinRT.Interop;

namespace Pulse.Views;

/// <summary>
/// Windows 11 Settings-style layout with horizontal icon + title + description cards
/// and right-aligned WinUI 3 controls.
/// </summary>
public static class SettingsView
{
    private static bool _showSetup = !ReportService.HasClientJson;

    public static UIElement Build(MainViewModel vm, MainWindow host)
    {
        var root = new StackPanel
        {
            Spacing = 12,
            Margin = new Thickness(28, 6, 28, 36),
            MaxWidth = 860,
            HorizontalAlignment = HorizontalAlignment.Left
        };

        // Status banner for OAuth import / connection progress / errors
        if (vm.IsConnecting)
        {
            root.Children.Add(new InfoBar
            {
                Severity = InfoBarSeverity.Informational,
                IsOpen = true,
                IsClosable = false,
                Title = "Waiting for Google sign-in",
                Message = "Complete the sign-in flow in your browser."
            });
        }
        else if (!string.IsNullOrWhiteSpace(vm.StatusNotice))
        {
            var isErr = vm.StatusNotice.Contains("Could not", StringComparison.OrdinalIgnoreCase) ||
                        vm.StatusNotice.Contains("Choose a", StringComparison.OrdinalIgnoreCase) ||
                        vm.StatusNotice.Contains("required", StringComparison.OrdinalIgnoreCase);
            root.Children.Add(new InfoBar
            {
                Severity = isErr ? InfoBarSeverity.Warning : InfoBarSeverity.Success,
                IsOpen = true,
                IsClosable = true,
                Message = vm.StatusNotice
            });
        }

        // Google Accounts section
        root.Children.Add(SectionLabel("Google accounts"));
        foreach (var key in vm.DashboardReport.Accounts)
        {
            UIElement titleEl;
            string? desc = null;
            if (vm.IsPrivacyOn)
            {
                titleEl = new TextBlock { Text = "Google account ••••", FontSize = 14, FontWeight = FontWeights.SemiBold };
            }
            else if (vm.DashboardReport.Emails is not null && vm.DashboardReport.Emails.TryGetValue(key, out var email))
            {
                titleEl = new TextBlock { Text = email, FontSize = 14, FontWeight = FontWeights.SemiBold, IsTextSelectionEnabled = true };
                desc = "Connected Google account";
            }
            else
            {
                titleEl = new TextBlock { Text = $"Google account · {key[..Math.Min(8, key.Length)]}", FontSize = 14, FontWeight = FontWeights.SemiBold };
                desc = "Reconnect to display verified email";
            }

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            if (!vm.IsPrivacyOn && (vm.DashboardReport.Emails is null || !vm.DashboardReport.Emails.ContainsKey(key)))
            {
                var reconnectBtn = new Button { Content = "Reconnect", IsEnabled = !vm.IsConnecting };
                var captured = key;
                reconnectBtn.Click += async (_, _) => await ConfirmReconnectAsync(vm, host, captured);
                actions.Children.Add(reconnectBtn);
            }
            var removeBtn = new Button { Content = "Remove", IsEnabled = !vm.IsConnecting };
            var removeId = key;
            removeBtn.Click += async (_, _) => await ConfirmRemoveAsync(vm, host, removeId);
            actions.Children.Add(removeBtn);

            root.Children.Add(SettingsCard("\uE77B", titleEl, desc, actions));
        }

        var connectBtn = new Button
        {
            IsEnabled = !vm.IsConnecting,
            Content = vm.IsConnecting
                ? "Connecting…"
                : vm.DashboardReport.Accounts.Length == 0 ? "Connect account" : "Add account",
            Background = new SolidColorBrush(UiHelpers.TealColor),
            Foreground = new SolidColorBrush(Colors.White),
            Padding = new Thickness(16, 6, 16, 6)
        };
        connectBtn.Click += (_, _) => _ = vm.RefreshAsync("connect");
        root.Children.Add(SettingsCard(
            "\uE710",
            vm.DashboardReport.Accounts.Length == 0 ? "Connect Google account" : "Add another Google account",
            ReportService.HasClientJson
                ? "OAuth client ready in %USERPROFILE%\\.pulse\\client.json"
                : "Import a Desktop app OAuth JSON file first",
            connectBtn));

        // Dashboard preferences section
        root.Children.Add(SectionLabel("Dashboard"));

        root.Children.Add(SettingsCard(
            "\uE8C7",
            "Currency",
            "Requested directly from the AdMob API",
            InlineCombo(
                vm.Spec.Groups["Content"]["Currency"],
                vm.Config.GetValueOrDefault("Currency", "USD"),
                v => v,
                v => vm.SetConfigValue("Currency", v))));

        root.Children.Add(SettingsCard(
            "\uE72C",
            "Today refresh interval",
            "How often Pulse checks today's earnings while open",
            InlineCombo(
                WidgetConfigHelper.TodayRefreshOptions.Select(x => x.ToString()).ToArray(),
                vm.Preferences.TodayRefreshMinutes.ToString(),
                v => v == "1" ? "Every minute" : $"Every {v} minutes",
                v => { if (int.TryParse(v, out var mins)) vm.SetTodayRefreshMinutes(mins); })));

        root.Children.Add(SettingsCard(
            "\uE823",
            "Other periods refresh",
            "Background refresh interval for Yesterday, 7 days, 30 days, and Month",
            InlineCombo(
                vm.Spec.Groups["Behavior"]["Refresh"],
                vm.Config.GetValueOrDefault("Refresh", "30"),
                v => v switch { "60" => "1 hour", "180" => "3 hours", _ => $"{v} minutes" },
                v => vm.SetConfigValue("Refresh", v))));

        var privacyToggle = new ToggleSwitch
        {
            IsOn = vm.IsPrivacyOn,
            OnContent = "On",
            OffContent = "Off",
            MinWidth = 70
        };
        privacyToggle.Toggled += (_, _) =>
        {
            if (privacyToggle.IsOn != vm.IsPrivacyOn) vm.SetConfigValue("Privacy", privacyToggle.IsOn ? "On" : "Off");
        };
        root.Children.Add(SettingsCard(
            "\uED1A",
            "Privacy mode",
            "Mask earnings and hide account emails on screen",
            privacyToggle));

        var startupToggle = new ToggleSwitch
        {
            IsOn = StartupService.IsEnabled,
            OnContent = "On",
            OffContent = "Off",
            MinWidth = 70
        };
        startupToggle.Toggled += (_, _) =>
        {
            if (startupToggle.IsOn == StartupService.IsEnabled) return;
            var (ok, message) = StartupService.SetEnabled(startupToggle.IsOn);
            vm.SetStatusNotice(message);
            if (!ok) startupToggle.IsOn = StartupService.IsEnabled;
        };
        root.Children.Add(SettingsCard(
            "\uE7E8",
            "Start with Windows",
            "Launch Pulse automatically and restore pinned desktop widgets on sign-in",
            startupToggle));

        // Earnings goal section
        root.Children.Add(SectionLabel("Earnings goal"));

        root.Children.Add(SettingsCard(
            "\uE787",
            "Goal period",
            "Track progress against a daily or monthly target",
            InlineCombo(
                vm.Spec.Groups["Goal"]["Cycle"],
                vm.Config.GetValueOrDefault("Cycle", "Daily"),
                v => v,
                v => vm.SetConfigValue("Cycle", v))));

        var currency = vm.Config.GetValueOrDefault("Currency", "USD");
        root.Children.Add(SettingsCard(
            "\uE735",
            "Earnings target",
            "Used for the Overview goal ring and Goal widget",
            InlineCombo(
                vm.Spec.Groups["Goal"]["Target"],
                vm.Config.GetValueOrDefault("Target", "500"),
                v => $"{currency} {v}",
                v => vm.SetConfigValue("Target", v))));

        // Google Cloud Setup expander card
        root.Children.Add(SectionLabel("Setup"));

        var importBtn = new Button { Content = "Import OAuth JSON…" };
        importBtn.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".json");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(host));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            var json = await File.ReadAllTextAsync(file.Path);
            var (_, message) = ReportService.SaveClientJson(json);
            vm.SetStatusNotice(message);
        };

        var setupContent = new StackPanel { Spacing = 12, Padding = new Thickness(4, 6, 4, 6) };
        setupContent.Children.Add(new TextBlock
        {
            Text = "Create a Desktop app OAuth client in Google Cloud and import its JSON file. Each Google account needs test access while the project is in testing. Pulse saves it locally to %USERPROFILE%\\.pulse\\client.json.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
            FontSize = 13
        });

        var setupActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        setupActions.Children.Add(importBtn);
        setupActions.Children.Add(new HyperlinkButton
        {
            Content = "Open Google Cloud clients",
            NavigateUri = new Uri("https://console.cloud.google.com/auth/clients")
        });
        setupContent.Children.Add(setupActions);

        var expander = new Expander
        {
            IsExpanded = _showSetup,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Header = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 14,
                Padding = new Thickness(0, 6, 0, 6),
                Children =
                {
                    new FontIcon { Glyph = "\uE753", FontSize = 18, Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray) },
                    new StackPanel
                    {
                        Spacing = 2,
                        Children =
                        {
                            new TextBlock { Text = "Google Cloud setup", FontSize = 14, FontWeight = FontWeights.SemiBold },
                            new TextBlock
                            {
                                Text = ReportService.HasClientJson ? "client.json is installed" : "Import your Desktop app OAuth JSON file",
                                FontSize = 12,
                                Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
                            }
                        }
                    }
                }
            },
            Content = setupContent
        };
        expander.Expanding += (_, _) => _showSetup = true;
        expander.Collapsed += (_, _) => _showSetup = false;
        root.Children.Add(expander);

        return new ScrollViewer
        {
            Content = root,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
    }

    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontSize = 13.5,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(2, 12, 0, 2)
    };

    private static Border SettingsCard(string glyph, string title, string? description, FrameworkElement rightControl) =>
        SettingsCard(
            glyph,
            new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold },
            description,
            rightControl);

    private static Border SettingsCard(string glyph, UIElement titleElement, string? description, FrameworkElement rightControl)
    {
        var grid = new Grid { ColumnSpacing = 16 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = glyph,
            FontSize = 17,
            Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
            VerticalAlignment = VerticalAlignment.Center
        };
        grid.Children.Add(icon);

        var textStack = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(titleElement);
        if (!string.IsNullOrWhiteSpace(description))
        {
            textStack.Children.Add(new TextBlock
            {
                Text = description,
                FontSize = 12,
                Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
        }
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        if (rightControl is FrameworkElement fe)
        {
            fe.VerticalAlignment = VerticalAlignment.Center;
        }
        Grid.SetColumn(rightControl, 2);
        grid.Children.Add(rightControl);

        return UiHelpers.CreatePanel(grid, padding: 16, radius: 10);
    }

    private static ComboBox InlineCombo(
        string[] values,
        string current,
        Func<string, string> labelFor,
        Action<string> onChange)
    {
        var labels = values.Select(labelFor).ToArray();
        var combo = new ComboBox
        {
            ItemsSource = labels,
            SelectedIndex = Math.Max(0, Array.IndexOf(values, current)),
            MinWidth = 170
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (combo.SelectedIndex >= 0 && combo.SelectedIndex < values.Length)
            {
                onChange(values[combo.SelectedIndex]);
            }
        };
        return combo;
    }

    private static async Task ConfirmRemoveAsync(MainViewModel vm, MainWindow host, string key)
    {
        var dialog = new ContentDialog
        {
            Title = "Remove this Google account?",
            Content = "This removes the local connection and clears cached reports.",
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = host.Content.XamlRoot
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await vm.RefreshAsync("remove", key);
        }
    }

    private static async Task ConfirmReconnectAsync(MainViewModel vm, MainWindow host, string key)
    {
        var dialog = new ContentDialog
        {
            Title = "Reconnect Google account?",
            Content = "Choose the same Google account. A successful sign-in replaces this connection and clears cached reports.",
            PrimaryButtonText = "Reconnect",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = host.Content.XamlRoot
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            await vm.RefreshAsync("connect", key);
        }
    }
}
