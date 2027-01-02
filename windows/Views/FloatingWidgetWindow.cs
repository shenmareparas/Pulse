using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Controls;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.Foundation;
using Windows.Graphics;

namespace Pulse.Views;

/// <summary>
/// Always-on-top compact floating WinUI 3 widget window using the shared WidgetCardControl.
/// </summary>
public sealed class FloatingWidgetWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly int _index;
    private readonly Action<int> _onOpenDashboard;
    private readonly Action<int> _onEditWidget;
    private readonly Grid _host = new() { Padding = new Thickness(12) };
    private Dictionary<string, string> _config = new(StringComparer.Ordinal);

    public FloatingWidgetWindow(
        MainViewModel vm,
        int index,
        string iconPath,
        Action<int> onOpenDashboard,
        Action<int> onEditWidget)
    {
        _vm = vm;
        _index = index;
        _onOpenDashboard = onOpenDashboard;
        _onEditWidget = onEditWidget;

        SystemBackdrop = new MicaBackdrop();
        AppWindow.SetIcon(iconPath);
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
        }

        Content = _host;
    }

    public async Task UpdateAsync(Dictionary<string, string> config, Report cachedReport)
    {
        _config = WidgetConfigHelper.CloneConfig(config);
        Title = config.GetValueOrDefault("Name", "Pulse Widget");
        var family = config.GetValueOrDefault("Family", "Medium");
        var w = family == "Small" ? 236 : 412;
        var h = family == "Large" ? 450 : 254;
        AppWindow.Resize(new SizeInt32(w, h));

        RenderCard(cachedReport);

        try
        {
            var fresh = await _vm.FetchFloatingReportAsync(_config);
            RenderCard(fresh);
        }
        catch
        {
            // Keep cached report visible if refresh fails.
        }
    }

    private void RenderCard(Report report)
    {
        _host.Children.Clear();
        var family = _config.GetValueOrDefault("Family", "Medium");
        var size = new Size(family == "Small" ? 190 : 360, family == "Large" ? 364 : 170);
        var card = new WidgetCardControl(_config, report, size);
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;

        var menu = new MenuFlyout();
        var refreshItem = new MenuFlyoutItem { Text = "Refresh" };
        refreshItem.Click += (_, _) => _ = UpdateAsync(_config, report);
        menu.Items.Add(refreshItem);

        var editItem = new MenuFlyoutItem { Text = "Edit widget" };
        editItem.Click += (_, _) => _onEditWidget(_index);
        menu.Items.Add(editItem);

        var openItem = new MenuFlyoutItem { Text = "Open dashboard" };
        openItem.Click += (_, _) => _onOpenDashboard(_index);
        menu.Items.Add(openItem);

        menu.Items.Add(new MenuFlyoutSeparator());
        var closeItem = new MenuFlyoutItem { Text = "Close" };
        closeItem.Click += (_, _) => Close();
        menu.Items.Add(closeItem);

        card.ContextFlyout = menu;
        card.Tapped += (_, _) => _onOpenDashboard(_index);
        _host.Children.Add(card);
    }
}
