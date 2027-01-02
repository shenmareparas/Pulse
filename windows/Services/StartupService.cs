using Microsoft.Win32;

namespace Pulse.Services;

/// <summary>
/// Manages launching Pulse automatically when the current user signs in to Windows.
/// </summary>
public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Pulse";

    public static bool IsEnabled
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
                var value = key?.GetValue(ValueName) as string;
                return !string.IsNullOrWhiteSpace(value);
            }
            catch
            {
                return false;
            }
        }
    }

    public static (bool Ok, string Message) SetEnabled(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
                ?? Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null)
            {
                return (false, "Could not open Windows startup registry key.");
            }

            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return (false, "Could not locate Pulse executable path.");
                }
                key.SetValue(ValueName, $"\"{exePath}\"");
                return (true, "Pulse will start automatically when you sign in.");
            }

            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return (true, "Removed Pulse from Windows startup.");
        }
        catch (Exception ex)
        {
            return (false, $"Could not update startup setting: {ex.Message}");
        }
    }
}
