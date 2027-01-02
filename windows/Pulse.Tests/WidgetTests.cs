using System.Text.Json;
using Pulse.Core;
using Xunit;

namespace Pulse.Tests;

public class WidgetTests
{
    private static readonly StudioSpec Spec = JsonSerializer.Deserialize<StudioSpec>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "studio.json")))!;

    [Fact]
    public void WidgetComponents_HidingMiddleRow_LeavesItAnchoredWhenNeighborsMove()
    {
        var components = new WidgetComponents("Earnings,Growth,Chart,Top apps");
        // Initial rows: Earnings, Growth, Chart, Top apps, Goal, Metrics
        Assert.Equal("Earnings,Growth,Chart,Top apps", components.Parts);

        // Hide Growth (middle row)
        components.SetEnabled("Growth", false);
        Assert.Equal("Earnings,Chart,Top apps", components.Parts);
        Assert.Equal(1, components.Rows.ToList().IndexOf("Growth"));

        // Neighbor of Chart going up should skip hidden Growth and return Earnings
        Assert.Equal("Earnings", components.Neighbor("Chart", -1));
        Assert.Equal("Top apps", components.Neighbor("Chart", 1));
        Assert.Null(components.Neighbor("Earnings", -1));

        // Moving Chart up swaps Earnings and Chart while Growth stays at index 1!
        components.Move("Chart", -1);
        Assert.Equal("Chart", components.Rows[0]);
        Assert.Equal("Growth", components.Rows[1]); // anchored!
        Assert.Equal("Earnings", components.Rows[2]);
        Assert.Equal("Top apps", components.Rows[3]);
        Assert.Equal("Chart,Earnings,Top apps", components.Parts);

        // Moving Earnings down swaps Earnings and Top apps while Growth stays at index 1!
        components.Move("Earnings", 1);
        Assert.Equal("Growth", components.Rows[1]);
        Assert.Equal("Chart,Top apps,Earnings", components.Parts);

        // Re-enabling Growth restores it right where it stayed
        components.SetEnabled("Growth", true);
        Assert.Equal("Chart,Growth,Top apps,Earnings", components.Parts);
    }

    [Fact]
    public void WidgetComponents_Reopen_PlacesHiddenRowsBelowVisible()
    {
        var components = new WidgetComponents("Goal,Earnings,InvalidName,Goal");
        Assert.Equal("Goal,Earnings", components.Parts);
        Assert.Equal(["Goal", "Earnings", "Growth", "Chart", "Top apps", "Metrics"], components.Rows);
    }

    [Fact]
    public void WidgetConfigHelper_TemplateDefaults_MatchStudioSpec()
    {
        var overview = WidgetConfigHelper.CreateTemplate(Spec, "Overview");
        Assert.Equal("Large", overview["Family"]);
        Assert.Equal("Earnings,Growth,Chart,Top apps", overview["Parts"]);
        Assert.Equal("System", overview["Background"]);

        var oled = WidgetConfigHelper.CreateTemplate(Spec, "OLED");
        Assert.Equal("Medium", oled["Family"]);
        Assert.Equal("OLED", oled["Background"]);

        var glass = WidgetConfigHelper.CreateTemplate(Spec, "Glass");
        Assert.Equal("Glass", glass["Background"]);

        var analytics = WidgetConfigHelper.CreateTemplate(Spec, "Analytics");
        Assert.Equal("Large", analytics["Family"]);
    }

    [Fact]
    public void WidgetConfigHelper_CreateTemplate_InheritsValidCurrencyFromSettings()
    {
        var settings = new Dictionary<string, string> { ["Currency"] = "INR" };
        var overview = WidgetConfigHelper.CreateTemplate(Spec, "Overview", settings);
        Assert.Equal("INR", overview["Currency"]);

        var invalid = new Dictionary<string, string> { ["Currency"] = "INVALID" };
        var fallback = WidgetConfigHelper.CreateTemplate(Spec, "Overview", invalid);
        Assert.Equal("USD", fallback["Currency"]);
    }

    [Fact]
    public void WidgetConfigHelper_ExportReimport_TwoIndependentWidgets()
    {
        var first = WidgetConfigHelper.CreateTemplate(Spec, "Overview");
        first["Name"] = "Daily Revenue";
        first["Family"] = "Small";
        first["Currency"] = "EUR";
        first["Parts"] = "Earnings,Goal";
        first["Background"] = "OLED";

        var second = WidgetConfigHelper.CreateTemplate(Spec, "Analytics");
        second["Name"] = "Weekly Metrics";
        second["Family"] = "Large";
        second["Currency"] = "JPY";
        second["Parts"] = "Metrics,Chart";
        second["Type"] = "Bars";
        second["UnknownLegacyKey"] = "ignored";

        var json1 = WidgetConfigHelper.SerializeConfig(first);
        var json2 = WidgetConfigHelper.SerializeConfig(second);

        var imported1 = WidgetConfigHelper.SanitizeImport(Spec, json1);
        var imported2 = WidgetConfigHelper.SanitizeImport(Spec, json2);

        Assert.NotNull(imported1);
        Assert.NotNull(imported2);
        Assert.Equal("Daily Revenue", imported1["Name"]);
        Assert.Equal("Small", imported1["Family"]);
        Assert.Equal("EUR", imported1["Currency"]);
        Assert.Equal("Earnings,Goal", imported1["Parts"]);
        Assert.Equal("OLED", imported1["Background"]);

        Assert.Equal("Weekly Metrics", imported2["Name"]);
        Assert.Equal("Large", imported2["Family"]);
        Assert.Equal("JPY", imported2["Currency"]);
        Assert.Equal("Metrics,Chart", imported2["Parts"]);
        Assert.Equal("Bars", imported2["Type"]);
        Assert.False(imported2.ContainsKey("UnknownLegacyKey"));
    }

    [Fact]
    public void WidgetConfigHelper_SanitizeImport_RejectsInvalidAndFiltersValues()
    {
        Assert.Null(WidgetConfigHelper.SanitizeImport(Spec, "{bad json"));
        Assert.Null(WidgetConfigHelper.SanitizeImport(Spec, "{\"Template\":\"DoesNotExist\"}"));

        var json = """
        {
          "Template": "Overview",
          "Name": "Test",
          "Family": "Huge",
          "Currency": "INVALID",
          "Parts": "Earnings,Bogus,Chart"
        }
        """;
        var imported = WidgetConfigHelper.SanitizeImport(Spec, json);
        Assert.NotNull(imported);
        Assert.Equal("Large", imported["Family"]); // falls back to template default
        Assert.Equal("USD", imported["Currency"]); // falls back to default
        Assert.Equal("Earnings,Chart", imported["Parts"]);
    }

    [Fact]
    public void StripSensitiveSnapshot_RemovesEmailsAndPublisherLabels()
    {
        var report = new Report
        {
            Earnings = "USD 248.63",
            Emails = new Dictionary<string, string> { ["acc1"] = "user@example.com" },
            PublisherLabels = new Dictionary<string, string> { ["accounts/pub-1"] = "user@example.com" }
        };

        var stripped = WidgetConfigHelper.StripSensitiveSnapshot(report);
        Assert.Null(stripped.Emails);
        Assert.Null(stripped.PublisherLabels);
        Assert.Equal("USD 248.63", stripped.Earnings);
    }

    [Fact]
    public void FormatPublisherLabel_HandlesPrivacyAndDuplicates()
    {
        var report = new Report
        {
            Publishers = ["accounts/pub-1234", "accounts/pub-5678"],
            PublisherLabels = new Dictionary<string, string>
            {
                ["accounts/pub-1234"] = "same@example.com",
                ["accounts/pub-5678"] = "same@example.com"
            }
        };

        Assert.Equal("All publishers", WidgetConfigHelper.FormatPublisherLabel("All", report));
        Assert.Equal("same@example.com · 1234", WidgetConfigHelper.FormatPublisherLabel("accounts/pub-1234", report));
        Assert.Equal("Publisher •1234", WidgetConfigHelper.FormatPublisherLabel("accounts/pub-1234", report, privacyOn: true));
    }

    [Fact]
    public void ValidateClientOAuthJson_ChecksDesktopClientShape()
    {
        var valid = """
        {
          "installed": {
            "client_id": "12345.apps.googleusercontent.com",
            "client_secret": "synthetic-secret",
            "auth_uri": "https://accounts.google.com/o/oauth2/auth",
            "token_uri": "https://oauth2.googleapis.com/token"
          }
        }
        """;
        Assert.True(WidgetConfigHelper.ValidateClientOAuthJson(valid, out var err));
        Assert.Equal("", err);

        Assert.False(WidgetConfigHelper.ValidateClientOAuthJson("""{"web":{}}""", out err));
        Assert.NotEmpty(err);
    }

    [Fact]
    public void Report_DeserializesFullPythonContract()
    {
        var json = """
        {
          "earnings": "USD 248.63",
          "growth": "18.3%",
          "status": "Sample data",
          "accounts": [],
          "publishers": ["accounts/pub-sample"],
          "publisherLabels": {"accounts/pub-sample": "demo@example.com"},
          "reportZone": "America/Los_Angeles",
          "reportDay": "2027-01-02",
          "summary": ["USD 248.63", "USD 210.09", "USD 458.72", "USD 6,120.00"],
          "weekly": [[100.0, 2000, 1500, 75.0, 66.67, 40], [90.0, 1800, 1400, 77.7, 64.28, 35]],
          "series": [[10.0, 200, 150, 75.0, 66.67, 4]],
          "unitRows": [["Banner", "USD 100.00", "12.5%"]],
          "apps": {"App A": "App A"},
          "ranking": [["App A", "USD 120.00"]],
          "metrics": {"CTR": "2.1%", "eCPM": "USD 4.00"},
          "detail": {"US": "USD 120.00"},
          "goal": 0.497,
          "trend": [180.0, 210.09, 248.63]
        }
        """;
        var report = JsonSerializer.Deserialize<Report>(json)!;
        Assert.Equal("USD 248.63", report.Earnings);
        Assert.Equal("America/Los_Angeles", report.ReportZone);
        Assert.Equal("2027-01-02", report.ReportDay);
        Assert.Equal(4, report.Summary!.Length);
        Assert.Equal(2, report.Weekly!.Length);
        Assert.Single(report.UnitRows!);
        Assert.Equal(3, report.Trend.Length);
    }

    [Fact]
    public void FormatUpdatedTimestamp_FormatsIsoDatesAndPreservesMessages()
    {
        var now = new DateTime(2027, 1, 2, 15, 0, 0);
        var todayResult = WidgetConfigHelper.FormatUpdatedTimestamp("2027-01-02T14:30", now);
        Assert.StartsWith("Updated ", todayResult);
        Assert.DoesNotContain("Jan", todayResult);

        var otherDay = WidgetConfigHelper.FormatUpdatedTimestamp("2027-01-01T09:15", now);
        Assert.StartsWith("Updated Jan 1", otherDay);

        Assert.Equal("Sample data", WidgetConfigHelper.FormatUpdatedTimestamp("Sample data", now));
    }
}
