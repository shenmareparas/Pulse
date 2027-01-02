using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Pulse.Services;
using Pulse.ViewModels;

namespace Pulse;

public partial class App : Application
{
    public static readonly string IconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Pulse.ico");

    private MainWindow _mainWindow = null!;
    private TrayService _tray = null!;
    private readonly MainViewModel _viewModel = new();
    private bool _exiting;

    public App()
    {
        InitializeComponent();
        UnhandledException += (s, e) =>
        {
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), e.Exception?.ToString() ?? e.Message);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _mainWindow = new MainWindow(
            _viewModel,
            IconPath,
            isExiting: () => _exiting,
            onHiddenToTray: () => _tray?.ShowHiddenToTrayNoticeOnce());
        _mainWindow.Activate();

        _tray = new TrayService(
            IconPath,
            onOpen: () => _mainWindow.DispatcherQueue.TryEnqueue(_mainWindow.RestoreFromTray),
            onRefresh: () => _mainWindow.DispatcherQueue.TryEnqueue(() => _ = _viewModel.RefreshAsync("sync")),
            onQuit: () => _mainWindow.DispatcherQueue.TryEnqueue(QuitApplication));

        _viewModel.StateChanged += () =>
        {
            var earnings = _viewModel.DashboardReport.Earnings;
            var tip = string.IsNullOrWhiteSpace(earnings) ? "Pulse" : $"Pulse · {earnings}";
            _tray.SetTooltip(tip);
        };

        _viewModel.Start();
    }

    private void QuitApplication()
    {
        _exiting = true;
        _mainWindow.CloseFloatingWindows();
        _tray.Dispose();
        _mainWindow.Close();
        Exit();
    }
}
