using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Pulse.Core;
using Pulse.ViewModels;
using Pulse.Views;
using Windows.Graphics;
using Windows.System;
using Windows.UI;

namespace Pulse;

public sealed class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly Func<bool> _isExiting;
    private readonly Action? _onHiddenToTray;
    private readonly NavigationView _nav;
    private readonly Grid _rootGrid;
    private readonly Grid _titleBar;
    private readonly TextBlock _pageTitleText;
    private readonly TextBlock _subtitleText;
    private readonly StackPanel _toolbarActions;
    private readonly ContentPresenter _contentHost;
    private readonly TextBlock _footerText;
    private readonly FontIcon _footerIcon;
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<int, FloatingWidgetWindow> _floatingWindows = new();
    private bool _syncingSelection;

    public MainWindow(MainViewModel vm, string iconPath, Func<bool> isExiting, Action? onHiddenToTray = null)
    {
        _vm = vm;
        _isExiting = isExiting;
        _onHiddenToTray = onHiddenToTray;

        Title = "Pulse";
        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon(iconPath);
        AppWindow.Resize(new SizeInt32(1160, 820));
        ExtendsContentIntoTitleBar = true;

        // Custom TitleBar
        _titleBar = new Grid
        {
            Height = 46,
            Padding = new Thickness(16, 0, 148, 0),
            Background = new SolidColorBrush(Colors.Transparent)
        };
        _titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        var titleImg = new BitmapImage(new Uri(iconPath)) { DecodePixelWidth = 48 };
        brand.Children.Add(new Image
        {
            Source = titleImg,
            Width = 20,
            Height = 20,
            Stretch = Stretch.Uniform
        });
        brand.Children.Add(new TextBlock
        {
            Text = "Pulse",
            FontSize = 13.5,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        _titleBar.Children.Add(brand);

        // NavigationView Shell
        _nav = new NavigationView
        {
            IsSettingsVisible = false,
            IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
            PaneDisplayMode = NavigationViewPaneDisplayMode.Left,
            OpenPaneLength = 220,
            IsPaneToggleButtonVisible = true
        };

        _nav.MenuItems.Add(new NavigationViewItemHeader { Content = "Dashboard" });
        _nav.MenuItems.Add(CreateNavItem("Overview", Symbol.Home));
        _nav.MenuItems.Add(CreateNavItem("Apps", Symbol.AllApps));
        _nav.MenuItems.Add(CreateNavItem("Reports", Symbol.Calendar));
        _nav.MenuItems.Add(new NavigationViewItemHeader { Content = "Workspace" });
        _nav.MenuItems.Add(CreateNavItem("Widgets", Symbol.Edit));
        _nav.MenuItems.Add(CreateNavItem("Settings", Symbol.Setting));

        _footerIcon = new FontIcon { Glyph = "\uE73E", FontSize = 13, Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray) };
        _footerText = UiHelpers.SecondaryText("Loading…", 12.5);
        _nav.PaneFooter = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(16, 12, 16, 16),
            Children = { _footerIcon, _footerText }
        };

        _nav.SelectionChanged += (_, e) =>
        {
            if (_syncingSelection || e.SelectedItem is not NavigationViewItem item || item.Tag is not string page) return;
            _vm.Navigate(page);
        };

        // Main detail header + content
        var detailGrid = new Grid();
        detailGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        detailGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var headerBar = new Grid
        {
            Padding = new Thickness(28, 16, 28, 10),
            ColumnSpacing = 16
        };
        headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titles = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        _pageTitleText = UiHelpers.HeadingText("Overview", 28);
        _subtitleText = UiHelpers.SecondaryText("", 12.5);
        titles.Children.Add(_pageTitleText);
        titles.Children.Add(_subtitleText);
        headerBar.Children.Add(titles);

        _toolbarActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(_toolbarActions, 1);
        headerBar.Children.Add(_toolbarActions);

        detailGrid.Children.Add(headerBar);

        _contentHost = new ContentPresenter
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch
        };
        Grid.SetRow(_contentHost, 1);
        detailGrid.Children.Add(_contentHost);

        _nav.Content = detailGrid;

        // Root grid holds either NavigationView or WidgetEditorView
        _rootGrid = new Grid();
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _rootGrid.Children.Add(_titleBar);
        Grid.SetRow(_nav, 1);
        _rootGrid.Children.Add(_nav);

        // Ctrl+R refresh shortcut
        var refreshAccel = new KeyboardAccelerator
        {
            Key = VirtualKey.R,
            Modifiers = VirtualKeyModifiers.Control
        };
        refreshAccel.Invoked += (s, e) =>
        {
            if (!_vm.IsEditing && !_vm.ShowingProgress)
            {
                _ = _vm.RefreshAsync("sync");
                e.Handled = true;
            }
        };
        _rootGrid.KeyboardAccelerators.Add(refreshAccel);

        Content = _rootGrid;
        SetTitleBar(_titleBar);

        // Keep the app alive in the system tray when pinned desktop widgets are open.
        AppWindow.Closing += (_, e) =>
        {
            if (!_isExiting() && _floatingWindows.Count > 0)
            {
                e.Cancel = true;
                AppWindow.Hide();
                _onHiddenToTray?.Invoke();
                return;
            }
            CloseFloatingWindows();
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_vm.ActiveRefreshMinutes) };
        _timer.Tick += (_, _) =>
        {
            if (_vm.IsEditing || _vm.ShowingProgress) return;
            _ = _vm.RefreshAsync("sync");
            RefreshAllFloatingWidgets();
        };
        _timer.Start();

        _vm.IntervalChanged += () => _timer.Interval = TimeSpan.FromMinutes(_vm.ActiveRefreshMinutes);
        _vm.WidgetSaved += index =>
        {
            if (_floatingWindows.ContainsKey(index)) OpenFloatingWidget(index);
        };
        _vm.StateChanged += Render;

        SelectNavItem(_vm.CurrentPage);
        Render();
        RestorePinnedWidgets();
    }

    public void RestoreFromTray()
    {
        AppWindow.Show();
        Activate();
    }

    private void RestorePinnedWidgets()
    {
        foreach (var pinned in _vm.Preferences.PinnedWidgets.ToArray())
        {
            if (pinned.Index >= 0 && pinned.Index < _vm.Widgets.Count)
            {
                OpenFloatingWidget(pinned.Index);
            }
            else
            {
                _vm.UnpinWidget(pinned.Index);
            }
        }
    }

    public void OpenFloatingWidget(int index)
    {
        if (index < 0 || index >= _vm.Widgets.Count) return;
        var widget = _vm.Widgets[index];
        var state = _vm.EnsurePinnedWidget(index);
        if (!_floatingWindows.TryGetValue(index, out var win))
        {
            win = new FloatingWidgetWindow(
                _vm,
                index,
                App.IconPath,
                state,
                onOpenDashboard: i =>
                {
                    RestoreFromTray();
                    _vm.OpenWidgetDashboard(i);
                },
                onEditWidget: i =>
                {
                    RestoreFromTray();
                    if (i >= 0 && i < _vm.Widgets.Count)
                    {
                        _vm.BeginEdit(WidgetConfigHelper.CloneConfig(_vm.Widgets[i].Config), i);
                    }
                },
                onUnpinWidget: i =>
                {
                    _vm.UnpinWidget(i);
                    if (_floatingWindows.TryGetValue(i, out var existing))
                    {
                        existing.Close();
                    }
                });
            win.Closed += (_, _) => _floatingWindows.Remove(index);
            _floatingWindows[index] = win;
            win.Activate();
        }
        else
        {
            win.Activate();
        }
        _ = win.UpdateAsync(widget.Config, widget.Report);
    }

    public void CloseFloatingWindows()
    {
        foreach (var win in _floatingWindows.Values.ToArray())
        {
            win.Close();
        }
        _floatingWindows.Clear();
    }

    private void RefreshAllFloatingWidgets()
    {
        foreach (var (index, win) in _floatingWindows.ToArray())
        {
            if (index >= _vm.Widgets.Count)
            {
                win.Close();
                continue;
            }
            var w = _vm.Widgets[index];
            _ = win.UpdateAsync(w.Config, w.Report);
        }
    }

    private static NavigationViewItem CreateNavItem(string label, Symbol symbol) => new()
    {
        Content = label,
        Tag = label,
        Icon = new SymbolIcon(symbol)
    };

    private void SelectNavItem(string page)
    {
        _syncingSelection = true;
        foreach (var item in _nav.MenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag as string == page)
            {
                _nav.SelectedItem = item;
                break;
            }
        }
        _syncingSelection = false;
    }

    private void Render()
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_vm.IsEditing)
            {
                _nav.Visibility = Visibility.Collapsed;
                var existing = _rootGrid.Children.OfType<WidgetEditorView>().FirstOrDefault();
                if (existing is null)
                {
                    var editor = new WidgetEditorView(_vm, this);
                    Grid.SetRow(editor, 1);
                    _rootGrid.Children.Add(editor);
                }
                else
                {
                    existing.Refresh();
                }
                return;
            }

            foreach (var oldEditor in _rootGrid.Children.OfType<WidgetEditorView>().ToArray())
            {
                _rootGrid.Children.Remove(oldEditor);
            }
            _nav.Visibility = Visibility.Visible;
            _nav.IsPaneOpen = true;
            _nav.IsEnabled = !_vm.IsConnecting;

            SelectNavItem(_vm.CurrentPage);
            _pageTitleText.Text = _vm.CurrentPage;
            _subtitleText.Text = _vm.Subtitle;

            var accountCount = _vm.DashboardReport.Accounts.Length;
            _footerIcon.Glyph = accountCount == 0 ? "\uE8B7" : "\uE77B";
            _footerText.Text = accountCount == 0
                ? (_vm.IsBusy ? "Loading…" : "Sample data")
                : $"{accountCount} connected";

            BuildToolbar();

            _contentHost.Content = _vm.CurrentPage switch
            {
                "Apps" => AnalyticsViews.BuildAppsPage(_vm),
                "Reports" => AnalyticsViews.BuildReportsPage(_vm),
                "Widgets" => WidgetsView.Build(_vm, this),
                "Settings" => SettingsView.Build(_vm, this),
                _ => AnalyticsViews.BuildOverviewPage(_vm)
            };
        });
    }

    private void BuildToolbar()
    {
        _toolbarActions.Children.Clear();

        if (_vm.CurrentPage == "Widgets")
        {
            var importBtn = new Button
            {
                Height = 34,
                Padding = new Thickness(12, 0, 12, 0),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 7,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE896", FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = "Import", VerticalAlignment = VerticalAlignment.Center }
                    }
                }
            };
            importBtn.Click += async (_, _) => await WidgetsView.ImportAsync(_vm, this);
            ToolTipService.SetToolTip(importBtn, "Import widget design");
            _toolbarActions.Children.Add(importBtn);
        }

        if (_vm.CurrentPage is "Overview" or "Apps" or "Reports")
        {
            var currentPeriod = _vm.Config.GetValueOrDefault("Period", "Today");
            var flyout = new MenuFlyout();
            foreach (var p in _vm.Spec.Groups["Content"]["Period"])
            {
                var item = new ToggleMenuFlyoutItem
                {
                    Text = p == "Month" ? "This month" : p,
                    IsChecked = p == currentPeriod
                };
                var captured = p;
                item.Click += (_, _) => _vm.SetConfigValue("Period", captured);
                flyout.Items.Add(item);
            }

            var periodBtn = new Button
            {
                Flyout = flyout,
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new FontIcon { Glyph = "\uE787", FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = currentPeriod == "Month" ? "This month" : currentPeriod, FontWeight = Microsoft.UI.Text.FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center }
                    }
                },
                Height = 34,
                MinWidth = 112,
                Padding = new Thickness(12, 0, 12, 0)
            };
            ToolTipService.SetToolTip(periodBtn, "Reporting period");
            AutomationProperties.SetName(periodBtn, "Reporting period");
            _toolbarActions.Children.Add(periodBtn);
        }

        var privacyBtn = new Button
        {
            IsEnabled = !_vm.IsConnecting,
            Height = 34,
            Width = 38,
            Padding = new Thickness(0),
            Content = new FontIcon
            {
                Glyph = _vm.IsPrivacyOn ? "\uED1A" : "\uE7B3",
                FontSize = 14
            }
        };
        privacyBtn.Click += (_, _) => _vm.TogglePrivacy();
        ToolTipService.SetToolTip(privacyBtn, _vm.IsPrivacyOn ? "Show earnings" : "Hide earnings");
        AutomationProperties.SetName(privacyBtn, _vm.IsPrivacyOn ? "Show earnings" : "Hide earnings");
        _toolbarActions.Children.Add(privacyBtn);

        var refreshContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        if (_vm.ShowingProgress)
        {
            refreshContent.Children.Add(new ProgressRing { IsActive = true, Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center });
        }
        else
        {
            refreshContent.Children.Add(new FontIcon { Glyph = "\uE72C", FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
        }
        refreshContent.Children.Add(new TextBlock { Text = "Refresh", VerticalAlignment = VerticalAlignment.Center });

        var refreshBtn = new Button
        {
            Content = refreshContent,
            Height = 34,
            Padding = new Thickness(12, 0, 12, 0),
            IsEnabled = !_vm.ShowingProgress && !_vm.IsConnecting
        };
        refreshBtn.Click += (_, _) => _ = _vm.RefreshAsync("sync");
        ToolTipService.SetToolTip(refreshBtn, "Refresh reports (Ctrl+R)");
        AutomationProperties.SetName(refreshBtn, "Refresh reports");
        _toolbarActions.Children.Add(refreshBtn);
    }
}
