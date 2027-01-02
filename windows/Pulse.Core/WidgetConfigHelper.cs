using System.Globalization;
using System.Text.Json;

namespace Pulse.Core;

public static class WidgetConfigHelper
{
    public const int MaxImportBytes = 32768;
    public const int MaxTextLength = 256;

    public static readonly string[] Families = ["Small", "Medium", "Large"];
    public static readonly string[] Pages = ["Overview", "Apps", "Reports", "Widgets", "Settings"];
    public static readonly int[] TodayRefreshOptions = [1, 5, 10, 15, 30];

    public static readonly string[] ReportAffectingKeys =
    [
        "Currency", "App", "Account", "Period", "Target", "Cycle",
        "Privacy", "Compact", "Decimals", "Comparison", "Rank by", "Trend window"
    ];

    public static Dictionary<string, string> CreateTemplate(
        StudioSpec spec,
        string name,
        IReadOnlyDictionary<string, string>? settings = null)
    {
        var config = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Name"] = name,
            ["Template"] = name,
            ["Parts"] = spec.Templates.GetValueOrDefault(name, ""),
            ["Family"] = name is "Overview" or "Analytics" ? "Large" : "Medium"
        };

        foreach (var group in spec.Groups.Values)
        {
            foreach (var (key, values) in group)
            {
                if (values.Length > 0) config[key] = values[0];
            }
        }

        if (name is "OLED" or "Glass")
        {
            config["Background"] = name;
        }

        if (settings is not null &&
            settings.TryGetValue("Currency", out var currency) &&
            spec.Groups.TryGetValue("Content", out var content) &&
            content.TryGetValue("Currency", out var allowed) &&
            allowed.Contains(currency, StringComparer.Ordinal))
        {
            config["Currency"] = currency;
        }

        return config;
    }

    public static Dictionary<string, string> CloneConfig(IDictionary<string, string> source) =>
        new(source, StringComparer.Ordinal);

    public static string[] OptionsFor(StudioSpec spec, string key, Report? report = null) => key switch
    {
        "Family" => Families,
        "Account" => report is null ? ["All"] : ["All", .. report.Publishers],
        "App" => report is null ? ["All"] : ["All", .. report.Apps.Keys.OrderBy(k => k, StringComparer.Ordinal)],
        _ => spec.Groups.Values.FirstOrDefault(g => g.ContainsKey(key))?[key] ?? []
    };

    public static Dictionary<string, string>? SanitizeImport(StudioSpec spec, string json)
    {
        if (string.IsNullOrWhiteSpace(json) || System.Text.Encoding.UTF8.GetByteCount(json) > MaxImportBytes)
        {
            return null;
        }

        Dictionary<string, string>? input;
        try
        {
            input = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
        }
        catch
        {
            return null;
        }

        if (input is null || !input.TryGetValue("Template", out var template) || !spec.Templates.ContainsKey(template))
        {
            return null;
        }

        var result = CreateTemplate(spec, template);
        foreach (var key in result.Keys.ToArray())
        {
            if (!input.TryGetValue(key, out var value) || value is null) continue;

            if (key == "Parts")
            {
                result[key] = new WidgetComponents(value).Parts;
            }
            else if (key is "App" or "Account" or "Name")
            {
                result[key] = value.Length > MaxTextLength ? value[..MaxTextLength] : value;
            }
            else if (key == "Template")
            {
                result[key] = template;
            }
            else if ((key == "Family" && Families.Contains(value, StringComparer.Ordinal)) ||
                     spec.Groups.Values.Any(g => g.TryGetValue(key, out var allowed) && allowed.Contains(value, StringComparer.Ordinal)))
            {
                result[key] = value;
            }
        }

        return result;
    }

    public static string SerializeConfig(IDictionary<string, string> config) =>
        JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });

    /// <summary>
    /// Removes account emails and publisher labels before persisting widget snapshots.
    /// </summary>
    public static Report StripSensitiveSnapshot(Report report) => report with
    {
        Emails = null,
        PublisherLabels = null
    };

    public static string FilterSignature(IReadOnlyDictionary<string, string> config) =>
        JsonSerializer.Serialize(ReportAffectingKeys.Select(k => config.GetValueOrDefault(k, "")));

    public static bool HasReportAffectingChange(IReadOnlyDictionary<string, string> oldConfig, IReadOnlyDictionary<string, string> newConfig) =>
        ReportAffectingKeys.Any(k => oldConfig.GetValueOrDefault(k, "") != newConfig.GetValueOrDefault(k, ""));

    public static string FormatPublisherLabel(string id, Report report, bool privacyOn = false)
    {
        if (id == "All") return "All publishers";
        var suffix = id.Length >= 4 ? id[^4..] : id;
        var fallback = id.StartsWith("accounts/", StringComparison.Ordinal) ? $"Publisher •{suffix}" : id;
        if (privacyOn || report.PublisherLabels is null || !report.PublisherLabels.TryGetValue(id, out var email) || string.IsNullOrWhiteSpace(email))
        {
            return fallback;
        }

        var duplicateCount = report.Publishers.Count(p =>
            report.PublisherLabels.TryGetValue(p, out var other) && other == email);
        return duplicateCount > 1 ? $"{email} · {suffix}" : email;
    }

    public static string FormatAppLabel(string id, Report report) =>
        id == "All" ? "All apps" : report.Apps.GetValueOrDefault(id, id);

    public static string FormatUpdatedTimestamp(string? status, DateTime? nowLocal = null)
    {
        if (string.IsNullOrWhiteSpace(status)) return "";
        if (DateTime.TryParseExact(
                status,
                "yyyy-MM-dd'T'HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            var today = (nowLocal ?? DateTime.Now).Date;
            return parsed.Date == today
                ? $"Updated {parsed:t}"
                : $"Updated {parsed:MMM d, t}";
        }

        return status;
    }

    public static bool ValidateClientOAuthJson(string json, out string error)
    {
        error = "";
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("installed", out var installed) || installed.ValueKind != JsonValueKind.Object)
            {
                error = "Choose a Google Desktop app OAuth JSON file with an \"installed\" section.";
                return false;
            }

            var clientId = installed.TryGetProperty("client_id", out var idEl) ? idEl.GetString() : null;
            var secret = installed.TryGetProperty("client_secret", out var secEl) ? secEl.GetString() : null;
            var authUri = installed.TryGetProperty("auth_uri", out var authEl) ? authEl.GetString() : null;
            var tokenUri = installed.TryGetProperty("token_uri", out var tokEl) ? tokEl.GetString() : null;

            if (string.IsNullOrWhiteSpace(clientId) || !clientId.EndsWith(".apps.googleusercontent.com", StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(secret) ||
                authUri != "https://accounts.google.com/o/oauth2/auth" ||
                tokenUri != "https://oauth2.googleapis.com/token")
            {
                error = "Choose a Google Desktop app OAuth JSON file with a client secret.";
                return false;
            }

            return true;
        }
        catch
        {
            error = "Could not parse the JSON file. Check the file format.";
            return false;
        }
    }

    public static string FormatMetricValue(string value) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? number.ToString("N0", CultureInfo.CurrentCulture)
            : value;
}
