using System.Text.Json;
using Pulse.Core;

namespace Pulse.Services;

public sealed class PreferencesStore
{
    private readonly string _root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Pulse");

    private string PathFor(string name) => Path.Combine(_root, name + ".json");

    public StudioSpec LoadSpec()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "studio.json");
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<StudioSpec>(json)
            ?? throw new InvalidOperationException("Could not load studio.json.");
    }

    public List<SavedWidget> LoadWidgets()
    {
        var path = PathFor("widgets");
        if (!File.Exists(path)) return [];
        try
        {
            var raw = File.ReadAllText(path);
            // Support modern SavedWidget list and legacy Dictionary<string,string> list.
            try
            {
                var modern = JsonSerializer.Deserialize<List<SavedWidget>>(raw);
                if (modern is not null && modern.All(w => w.Config is not null && w.Report is not null))
                {
                    return modern;
                }
            }
            catch
            {
                // Fall through to legacy format.
            }

            var legacy = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(raw);
            return legacy?.Select(c => new SavedWidget(c, new Report())).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    public void SaveWidgets(IEnumerable<SavedWidget> widgets)
    {
        var sanitized = widgets
            .Select(w => new SavedWidget(
                WidgetConfigHelper.CloneConfig(w.Config),
                WidgetConfigHelper.StripSensitiveSnapshot(w.Report)))
            .ToList();
        WriteAtomic(PathFor("widgets"), JsonSerializer.Serialize(sanitized));
    }

    public Dictionary<string, string> LoadDashboardConfig(StudioSpec spec)
    {
        var path = PathFor("dashboard");
        if (File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
                if (loaded is not null && loaded.ContainsKey("Template"))
                {
                    return loaded;
                }
            }
            catch
            {
                // Fall back to defaults.
            }
        }
        return WidgetConfigHelper.CreateTemplate(spec, "Overview");
    }

    public void SaveDashboardConfig(Dictionary<string, string> config) =>
        WriteAtomic(PathFor("dashboard"), JsonSerializer.Serialize(config));

    public DashboardPreferences LoadPreferences()
    {
        var path = PathFor("preferences");
        if (File.Exists(path))
        {
            try
            {
                return JsonSerializer.Deserialize<DashboardPreferences>(File.ReadAllText(path)) ?? new();
            }
            catch
            {
                return new();
            }
        }
        return new();
    }

    public void SavePreferences(DashboardPreferences preferences) =>
        WriteAtomic(PathFor("preferences"), JsonSerializer.Serialize(preferences));

    private void WriteAtomic(string path, string content)
    {
        Directory.CreateDirectory(_root);
        var temp = path + ".tmp";
        File.WriteAllText(temp, content);
        File.Move(temp, path, overwrite: true);
    }
}
