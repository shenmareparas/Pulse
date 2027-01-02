using System.Text.Json.Serialization;

namespace Pulse.Core;

public sealed record StudioSpec(
    [property: JsonPropertyName("templates")] Dictionary<string, string> Templates,
    [property: JsonPropertyName("groups")] Dictionary<string, Dictionary<string, string[]>> Groups);

public sealed record Report
{
    [JsonPropertyName("earnings")] public string Earnings { get; init; } = "—";
    [JsonPropertyName("growth")] public string Growth { get; init; } = "";
    [JsonPropertyName("status")] public string Status { get; init; } = "";
    [JsonPropertyName("accounts")] public string[] Accounts { get; init; } = [];
    [JsonPropertyName("publishers")] public string[] Publishers { get; init; } = [];
    [JsonPropertyName("publisherLabels")] public Dictionary<string, string>? PublisherLabels { get; init; }
    [JsonPropertyName("reportZone")] public string? ReportZone { get; init; }
    [JsonPropertyName("reportDay")] public string? ReportDay { get; init; }
    [JsonPropertyName("summary")] public string[]? Summary { get; init; }
    [JsonPropertyName("weekly")] public double?[][]? Weekly { get; init; }
    [JsonPropertyName("series")] public double?[][]? Series { get; init; }
    [JsonPropertyName("unitRows")] public string[][]? UnitRows { get; init; }
    [JsonPropertyName("emails")] public Dictionary<string, string>? Emails { get; init; }
    [JsonPropertyName("apps")] public Dictionary<string, string> Apps { get; init; } = new();
    [JsonPropertyName("ranking")] public string[][] Ranking { get; init; } = [];
    [JsonPropertyName("metrics")] public Dictionary<string, string> Metrics { get; init; } = new();
    [JsonPropertyName("detail")] public Dictionary<string, string> Detail { get; init; } = new();
    [JsonPropertyName("goal")] public double Goal { get; init; }
    [JsonPropertyName("trend")] public double[] Trend { get; init; } = [];
}

public sealed record SavedWidget(
    [property: JsonPropertyName("config")] Dictionary<string, string> Config,
    [property: JsonPropertyName("report")] Report Report);

public sealed class PinnedDesktopWidget
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("x")]
    public int? X { get; set; }

    [JsonPropertyName("y")]
    public int? Y { get; set; }

    [JsonPropertyName("alwaysOnTop")]
    public bool AlwaysOnTop { get; set; }

    [JsonPropertyName("locked")]
    public bool Locked { get; set; }
}

public sealed class DashboardPreferences
{
    [JsonPropertyName("todayRefreshMinutes")]
    public int TodayRefreshMinutes { get; set; } = 5;

    [JsonPropertyName("pinnedWidgets")]
    public List<PinnedDesktopWidget> PinnedWidgets { get; set; } = [];
}

public sealed record ReportRequest(
    [property: JsonPropertyName("config")] Dictionary<string, string> Config,
    [property: JsonPropertyName("op")] string Op = "read",
    [property: JsonPropertyName("id")] string Id = "",
    [property: JsonPropertyName("kind")] string Kind = "network",
    [property: JsonPropertyName("dim")] string Dim = "",
    [property: JsonPropertyName("settings")] bool Settings = false,
    [property: JsonPropertyName("dashboard")] bool Dashboard = true);
