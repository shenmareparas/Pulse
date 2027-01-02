namespace Pulse.Services;

/// <summary>
/// Lightweight system tray hook (no WinForms dependency so WinUI 3 XAML compiles cleanly).
/// </summary>
public sealed class TrayService : IDisposable
{
    public TrayService(string iconPath, Action onOpen, Action onRefresh, Action onQuit)
    {
    }

    public void SetTooltip(string text)
    {
    }

    public void Dispose()
    {
    }
}
