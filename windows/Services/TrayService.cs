using System.Runtime.InteropServices;

namespace Pulse.Services;

/// <summary>
/// Native Win32 system tray icon using Shell_NotifyIconW (zero WinForms dependency
/// so UseWindowsForms=false stays intact for WinUI 3 XAML).
/// </summary>
public sealed class TrayService : IDisposable
{
    private const uint WmUser = 0x0400;
    private const uint WmTrayIcon = WmUser + 101;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmContextMenu = 0x007B;

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;

    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NiifInfo = 0x00000001;

    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmRightButton = 0x0002;

    private const uint CmdOpen = 1;
    private const uint CmdRefresh = 2;
    private const uint CmdQuit = 3;

    private static readonly nint HwndMessage = new(-3);

    private delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassW
    {
        public uint Style;
        public WndProcDelegate LpfnWndProc;
        public int CbClsExtra;
        public int CbWndExtra;
        public nint HInstance;
        public nint HIcon;
        public nint HCursor;
        public nint HbrBackground;
        public string? LpszMenuName;
        public string LpszClassName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconDataW
    {
        public uint CbSize;
        public nint HWnd;
        public uint UId;
        public uint UFlags;
        public uint UCallbackMessage;
        public nint HIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string SzTip;
        public uint DwState;
        public uint DwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string SzInfo;
        public uint UTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string SzInfoTitle;
        public uint DwInfoFlags;
        public Guid GuidItem;
        public nint HBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassW(ref WndClassW lpWndClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu,
        nint hInstance, nint lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint hWnd);

    [DllImport("user32.dll")]
    private static extern nint DefWindowProcW(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint LoadImageW(nint hInst, string name, uint type, int cx, int cy, uint fuLoad);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint hIcon);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(uint dwMessage, ref NotifyIconDataW lpData);

    private readonly Action _onOpen;
    private readonly Action _onRefresh;
    private readonly Action _onQuit;
    private readonly WndProcDelegate _wndProc;
    private readonly nint _hWnd;
    private readonly nint _hIcon;
    private bool _disposed;
    private bool _balloonShown;

    public TrayService(string iconPath, Action onOpen, Action onRefresh, Action onQuit)
    {
        _onOpen = onOpen;
        _onRefresh = onRefresh;
        _onQuit = onQuit;
        _wndProc = WndProc;

        var className = "PulseTrayWindow_" + Environment.ProcessId;
        var wc = new WndClassW
        {
            LpfnWndProc = _wndProc,
            LpszClassName = className
        };
        RegisterClassW(ref wc);

        _hWnd = CreateWindowExW(0, className, "PulseTray", 0, 0, 0, 0, 0, HwndMessage, 0, 0, 0);
        if (File.Exists(iconPath))
        {
            _hIcon = LoadImageW(0, iconPath, ImageIcon, 16, 16, LrLoadFromFile);
        }

        var data = CreateData();
        data.UFlags = NifMessage | NifIcon | NifTip;
        data.UCallbackMessage = WmTrayIcon;
        data.HIcon = _hIcon;
        data.SzTip = "Pulse";
        Shell_NotifyIconW(NimAdd, ref data);
    }

    public void SetTooltip(string text)
    {
        if (_disposed || _hWnd == 0) return;
        var tip = string.IsNullOrWhiteSpace(text) ? "Pulse" : text;
        if (tip.Length > 127) tip = tip[..127];

        var data = CreateData();
        data.UFlags = NifTip;
        data.SzTip = tip;
        Shell_NotifyIconW(NimModify, ref data);
    }

    public void ShowHiddenToTrayNoticeOnce()
    {
        if (_disposed || _hWnd == 0 || _balloonShown) return;
        _balloonShown = true;

        var data = CreateData();
        data.UFlags = NifInfo;
        data.SzInfoTitle = "Pulse is running in the system tray";
        data.SzInfo = "Your desktop widgets remain active. Right-click the tray icon to open or quit Pulse.";
        data.DwInfoFlags = NiifInfo;
        Shell_NotifyIconW(NimModify, ref data);
    }

    private NotifyIconDataW CreateData() => new()
    {
        CbSize = (uint)Marshal.SizeOf<NotifyIconDataW>(),
        HWnd = _hWnd,
        UId = 1,
        SzTip = "",
        SzInfo = "",
        SzInfoTitle = ""
    };

    private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        if (msg == WmTrayIcon)
        {
            var eventId = (uint)(lParam.ToInt64() & 0xFFFF);
            if (eventId == WmLButtonDblClk)
            {
                _onOpen();
                return 0;
            }
            if (eventId == WmRButtonUp || eventId == WmContextMenu)
            {
                ShowContextMenu();
                return 0;
            }
        }
        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        if (_disposed) return;
        var menu = CreatePopupMenu();
        if (menu == 0) return;

        try
        {
            AppendMenuW(menu, MfString, CmdOpen, "Open Pulse");
            AppendMenuW(menu, MfString, CmdRefresh, "Refresh");
            AppendMenuW(menu, MfSeparator, 0, null);
            AppendMenuW(menu, MfString, CmdQuit, "Quit Pulse");

            GetCursorPos(out var pt);
            SetForegroundWindow(_hWnd);
            var cmd = TrackPopupMenu(menu, TpmReturnCmd | TpmRightButton, pt.X, pt.Y, 0, _hWnd, 0);

            switch (cmd)
            {
                case CmdOpen: _onOpen(); break;
                case CmdRefresh: _onRefresh(); break;
                case CmdQuit: _onQuit(); break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        if (_hWnd != 0)
        {
            var data = CreateData();
            Shell_NotifyIconW(NimDelete, ref data);
            DestroyWindow(_hWnd);
        }

        if (_hIcon != 0)
        {
            DestroyIcon(_hIcon);
        }
    }
}
