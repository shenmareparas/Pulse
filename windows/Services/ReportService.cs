using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Pulse.Core;

namespace Pulse.Services;

public sealed class ReportService
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public async Task<Report> RequestAsync(
        Dictionary<string, string> config,
        string op = "read",
        string id = "",
        string kind = "network",
        string dim = "",
        bool settings = false,
        bool dashboard = true,
        CancellationToken cancellationToken = default)
    {
        var (fileName, arguments) = ResolveExecutable();
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardInputEncoding = Utf8NoBom,
            StandardOutputEncoding = Utf8NoBom,
            StandardErrorEncoding = Utf8NoBom
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start reporting helper.");

        var payload = new ReportRequest(config, op, id, kind, dim, settings, dashboard);
        var json = JsonSerializer.Serialize(payload);
        await process.StandardInput.WriteAsync(json.AsMemory(), cancellationToken);
        process.StandardInput.Close();

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        var output = await outputTask;
        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
        {
            _ = await errorTask; // Drain stderr without logging secrets or tokens.
            throw new InvalidOperationException("Reporting helper failed.");
        }

        return JsonSerializer.Deserialize<Report>(output)
            ?? throw new InvalidOperationException("Invalid report payload.");
    }

    public static string ClientJsonPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".pulse", "client.json");

    public static bool HasClientJson => File.Exists(ClientJsonPath);

    public static (bool Ok, string Message) SaveClientJson(string rawJson)
    {
        if (!WidgetConfigHelper.ValidateClientOAuthJson(rawJson, out var error))
        {
            return (false, error);
        }

        try
        {
            var folder = Path.GetDirectoryName(ClientJsonPath)!;
            Directory.CreateDirectory(folder);
            var temp = ClientJsonPath + ".tmp";
            File.WriteAllText(temp, rawJson, Utf8NoBom);
            File.Move(temp, ClientJsonPath, overwrite: true);
            return (true, "OAuth client saved. Select Connect Google account.");
        }
        catch
        {
            return (false, "Could not import the file. Check file permissions.");
        }
    }

    private static (string FileName, string Arguments) ResolveExecutable()
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "pulse-report.exe");
        if (File.Exists(bundled))
        {
            return (bundled, "");
        }

        // Dev fallback when running from source before running PyInstaller.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 6 && dir is not null; i++)
        {
            var script = Path.Combine(dir.FullName, "desktop", "pulse.py");
            if (File.Exists(script))
            {
                var venvPython = Path.Combine(dir.FullName, "desktop", ".venv", "Scripts", "python.exe");
                var python = File.Exists(venvPython) ? venvPython : "python";
                return (python, $"\"{script}\"");
            }
            dir = dir.Parent;
        }

        return (bundled, "");
    }
}
