using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Pulse.Controls;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using WinRT;
using WinRT.Interop;

namespace Pulse.Views;

/// <summary>
/// Frameless, borderless desktop widget window using the shared WidgetCardControl.
/// Uses DesktopAcrylicController with IsInputActive = true so Glass stays translucent
/// even when unfocused, removes all Win32/DWM borders, hides from Alt+Tab/taskbar,
/// supports dragging, position locking, always-on-top, and persists its screen position.
/// </summary>
public sealed class FloatingWidgetWindow : Window
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const int GwlHWndParent = -8;

    private const long WsPopup = 0x80000000L;
    private const long WsCaption = 0x00C00000L;
    private const long WsThickFrame = 0x00040000L;
    private const long WsMinimizeBox = 0x00020000L;
    private const long WsMaximizeBox = 0x00010000L;
    private const long WsSysMenu = 0x00080000L;
    private const long WsBorder = 0x00800000L;
    private const long WsDlgFrame = 0x00400000L;

    private const long WsExToolWindow = 0x00000080L;
    private const long WsExDlgModalFrame = 0x00000001L;
    private const long WsExWindowEdge = 0x00000100L;
    private const long WsExClientEdge = 0x00000200L;
    private const long WsExStaticEdge = 0x00020000L;

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpFrameChanged = 0x0020;

    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwcpRound = 2;
    private const int DwmwaColorNone = unchecked((int)0xFFFFFFFE);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Margins
    {
        public int Left;
        public int Right;
        public int Top;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr64(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowW(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindowExW(nint parentHandle, nint childAfter, string? className, string? windowTitle);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(nint hwnd, ref Margins margins);

    private readonly MainViewModel _vm;
    private readonly int _index;
    private readonly Action<int> _onOpenDashboard;
    private readonly Action<int> _onEditWidget;
    private readonly Action<int> _onUnpinWidget;
    private readonly Grid _host = new()
    {
        Background = new SolidColorBrush(Colors.Transparent),
        RequestedTheme = ElementTheme.Dark
    };
    private readonly nint _hwnd;

    private DesktopAcrylicController? _acrylicController;
    private SystemBackdropConfiguration? _backdropConfig;
    private Dictionary<string, string> _config = new(StringComparer.Ordinal);
    private Report _lastReport = new();
    private bool _alwaysOnTop;
    private bool _locked;
    private bool _dragging;
    private NativePoint _dragStartCursor;
    private PointInt32 _dragStartWindow;

    public FloatingWidgetWindow(
        MainViewModel vm,
        int index,
        string iconPath,
        PinnedDesktopWidget state,
        Action<int> onOpenDashboard,
        Action<int> onEditWidget,
        Action<int> onUnpinWidget)
    {
        _vm = vm;
        _index = index;
        _alwaysOnTop = state.AlwaysOnTop;
        _locked = state.Locked;
        _onOpenDashboard = onOpenDashboard;
        _onEditWidget = onEditWidget;
        _onUnpinWidget = onUnpinWidget;

        _hwnd = WindowNative.GetWindowHandle(this);
        AppWindow.SetIcon(iconPath);

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(false, false);
            presenter.IsResizable = false;
            presenter.IsMinimizable = false;
            presenter.IsMaximizable = false;
            presenter.IsAlwaysOnTop = _alwaysOnTop;
        }

        // Strip all Win32 border/frame styles and use a pure WS_POPUP window.
        var style = GetWindowLongPtr64(_hwnd, GwlStyle).ToInt64();
        style &= ~(WsCaption | WsThickFrame | WsMinimizeBox | WsMaximizeBox | WsSysMenu | WsBorder | WsDlgFrame);
        style |= WsPopup;
        SetWindowLongPtr64(_hwnd, GwlStyle, (nint)style);

        // Hide from Alt+Tab / taskbar and strip any 3D/edge styles.
        var exStyle = GetWindowLongPtr64(_hwnd, GwlExStyle).ToInt64();
        exStyle &= ~(WsExDlgModalFrame | WsExWindowEdge | WsExClientEdge | WsExStaticEdge);
        exStyle |= WsExToolWindow;
        SetWindowLongPtr64(_hwnd, GwlExStyle, (nint)exStyle);

        SetWindowPos(_hwnd, 0, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoZOrder | SwpFrameChanged);

        // Extend DWM frame across the full client area for clean alpha/acrylic compositing.
        var fullMargins = new Margins { Left = -1, Right = -1, Top = -1, Bottom = -1 };
        _ = DwmExtendFrameIntoClientArea(_hwnd, ref fullMargins);

        // Windows 11 rounded corners + explicitly disable the DWM 1px outer border.
        int cornerPref = DwmwcpRound;
        _ = DwmSetWindowAttribute(_hwnd, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));
        int borderNone = DwmwaColorNone;
        _ = DwmSetWindowAttribute(_hwnd, DwmwaBorderColor, ref borderNone, sizeof(int));

        if (state.X is int x && state.Y is int y)
        {
            AppWindow.Move(new PointInt32(x, y));
        }

        ApplyDesktopPinning();

        _host.PointerPressed += OnPointerPressed;
        _host.PointerMoved += OnPointerMoved;
        _host.PointerReleased += OnPointerReleased;
        _host.PointerCaptureLost += (_, _) => _dragging = false;
        _host.DoubleTapped += (_, _) => _onOpenDashboard(_index);

        Closed += (_, _) => DisposeAcrylic();
        Content = _host;
    }

    private double DpiScale
    {
        get
        {
            var dpi = GetDpiForWindow(_hwnd);
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
    }

    public async Task UpdateAsync(Dictionary<string, string> config, Report cachedReport)
    {
        _config = _vm.WithSettingsCurrency(config);
        _lastReport = cachedReport;
        Title = _config.GetValueOrDefault("Name", "Pulse Widget");

        var (logicalW, logicalH) = CardLogicalSize();
        var scale = DpiScale;
        AppWindow.ResizeClient(new SizeInt32(
            (int)Math.Round(logicalW * scale),
            (int)Math.Round(logicalH * scale)));

        RenderCard(cachedReport);

        try
        {
            var fresh = await _vm.FetchFloatingReportAsync(_config);
            _lastReport = fresh;
            RenderCard(fresh);
        }
        catch
        {
            // Keep cached report visible if refresh fails.
        }
    }

    private (double Width, double Height) CardLogicalSize()
    {
        var family = _config.GetValueOrDefault("Family", "Medium");
        return (family == "Small" ? 190 : 360, family == "Large" ? 364 : 170);
    }

    private void UpdateBackdrop(bool isGlass)
    {
        if (!isGlass)
        {
            DisposeAcrylic();
            return;
        }

        if (_acrylicController is not null || !DesktopAcrylicController.IsSupported())
        {
            return;
        }

        _backdropConfig = new SystemBackdropConfiguration
        {
            IsInputActive = true, // Keep real translucent acrylic active even when unfocused!
            Theme = SystemBackdropTheme.Dark
        };

        _acrylicController = new DesktopAcrylicController
        {
            Kind = DesktopAcrylicKind.Thin,
            TintColor = Color.FromArgb(255, 22, 26, 36),
            TintOpacity = 0.22f,
            LuminosityOpacity = 0.38f,
            FallbackColor = Color.FromArgb(230, 22, 26, 36)
        };
        _acrylicController.AddSystemBackdropTarget(this.As<ICompositionSupportsSystemBackdrop>());
        _acrylicController.SetSystemBackdropConfiguration(_backdropConfig);
    }

    private void DisposeAcrylic()
    {
        if (_acrylicController is not null)
        {
            _acrylicController.Dispose();
            _acrylicController = null;
        }
        _backdropConfig = null;
    }

    private void RenderCard(Report report)
    {
        var isGlass = _config.GetValueOrDefault("Background", "System") == "Glass";
        UpdateBackdrop(isGlass);

        _host.Children.Clear();
        var (w, h) = CardLogicalSize();
        var card = new WidgetCardControl(_config, report, new Size(w, h), isDesktopWidget: true)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        var menu = new MenuFlyout();

        var refreshItem = new MenuFlyoutItem { Text = "Refresh", Icon = new FontIcon { Glyph = "\uE72C" } };
        refreshItem.Click += (_, _) => _ = UpdateAsync(_config, _lastReport);
        menu.Items.Add(refreshItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var onTopItem = new ToggleMenuFlyoutItem { Text = "Always on top", IsChecked = _alwaysOnTop };
        onTopItem.Click += (_, _) =>
        {
            _alwaysOnTop = onTopItem.IsChecked;
            ApplyDesktopPinning();
            PersistState();
        };
        menu.Items.Add(onTopItem);

        var lockItem = new ToggleMenuFlyoutItem { Text = "Lock position", IsChecked = _locked };
        lockItem.Click += (_, _) =>
        {
            _locked = lockItem.IsChecked;
            PersistState();
        };
        menu.Items.Add(lockItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var editItem = new MenuFlyoutItem { Text = "Edit widget", Icon = new FontIcon { Glyph = "\uE70F" } };
        editItem.Click += (_, _) => _onEditWidget(_index);
        menu.Items.Add(editItem);

        var openItem = new MenuFlyoutItem { Text = "Open dashboard", Icon = new FontIcon { Glyph = "\uE80F" } };
        openItem.Click += (_, _) => _onOpenDashboard(_index);
        menu.Items.Add(openItem);

        menu.Items.Add(new MenuFlyoutSeparator());

        var removeItem = new MenuFlyoutItem { Text = "Remove from desktop", Icon = new FontIcon { Glyph = "\uE711" } };
        removeItem.Click += (_, _) => _onUnpinWidget(_index);
        menu.Items.Add(removeItem);

        _host.ContextFlyout = menu;
        _host.Children.Add(card);
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_locked) return;
        var point = e.GetCurrentPoint(_host);
        if (!point.Properties.IsLeftButtonPressed) return;

        if (!GetCursorPos(out _dragStartCursor)) return;
        _dragStartWindow = AppWindow.Position;
        _dragging = true;
        _host.CapturePointer(e.Pointer);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        if (!GetCursorPos(out var current)) return;
        AppWindow.Move(new PointInt32(
            _dragStartWindow.X + (current.X - _dragStartCursor.X),
            _dragStartWindow.Y + (current.Y - _dragStartCursor.Y)));
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        _host.ReleasePointerCapture(e.Pointer);
        PersistState();
    }

    private void PersistState()
    {
        var pos = AppWindow.Position;
        _vm.UpdatePinnedWidget(_index, pos.X, pos.Y, _alwaysOnTop, _locked);
    }

    private void ApplyDesktopPinning()
    {
        if (_alwaysOnTop)
        {
            SetWindowLongPtr64(_hwnd, GwlHWndParent, 0);
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                p.IsAlwaysOnTop = true;
            }
        }
        else
        {
            if (AppWindow.Presenter is OverlappedPresenter p)
            {
                p.IsAlwaysOnTop = false;
            }
            var owner = FindDesktopOwnerWindow();
            if (owner != 0)
            {
                SetWindowLongPtr64(_hwnd, GwlHWndParent, owner);
            }
        }
    }

    private static nint FindDesktopOwnerWindow()
    {
        var progman = FindWindowW("Progman", null);
        if (progman != 0 && FindWindowExW(progman, 0, "SHELLDLL_DefView", null) != 0)
        {
            return progman;
        }

        nint worker = 0;
        while ((worker = FindWindowExW(0, worker, "WorkerW", null)) != 0)
        {
            if (FindWindowExW(worker, 0, "SHELLDLL_DefView", null) != 0)
            {
                return worker;
            }
        }

        return progman;
    }
}
