using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Pulse.Controls;
using Pulse.Core;
using Pulse.ViewModels;
using Windows.UI;

namespace Pulse.Views;

public static class AnalyticsViews
{
    public static UIElement BuildOverviewPage(MainViewModel vm) => WrapScroll(BuildAnalyticsBody(vm, "Overview"));
    public static UIElement BuildAppsPage(MainViewModel vm) => WrapScroll(BuildAnalyticsBody(vm, "Apps"));
    public static UIElement BuildReportsPage(MainViewModel vm) => WrapScroll(BuildAnalyticsBody(vm, "Reports"));

    private static ScrollViewer WrapScroll(UIElement content) => new()
    {
        Content = content,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto
    };

    private static UIElement BuildAnalyticsBody(MainViewModel vm, string page)
    {
        var stack = new StackPanel
        {
            Spacing = 16,
            Margin = new Thickness(28, 6, 28, 32),
            MaxWidth = 1180,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        if (vm.IsPrivacyOn)
        {
            stack.Children.Add(BuildEmptyState(
                "\uED1A",
                "Privacy mode is on",
                "Use the eye button in the toolbar to show earnings."));
            return stack;
        }

        stack.Children.Add(new FilterBarControl(vm));

        if (page == "Reports")
        {
            stack.Children.Add(BuildReportControls(vm));
        }

        var report = vm.CurrentReport;
        if (report.Trend.Length == 0)
        {
            if (vm.ShowingProgress)
            {
                stack.Children.Add(new ProgressRing
                {
                    IsActive = true,
                    Width = 36,
                    Height = 36,
                    Margin = new Thickness(0, 80, 0, 80),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            else
            {
                stack.Children.Add(BuildEmptyState(
                    "\uE9D2",
                    "No report available",
                    "Click Refresh to load this report."));
            }
            return stack;
        }

        if (page == "Apps")
        {
            stack.Children.Add(BuildAppList(vm, report, showAll: true));
            return stack;
        }

        // Hero Row (Earnings + Goal on Overview)
        if (page == "Overview")
        {
            var hero = new Grid { ColumnSpacing = 14 };
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var earningsCard = BuildEarningsCard(vm, report);
            hero.Children.Add(earningsCard);

            var goalCard = new GoalRingControl(
                vm.Config.GetValueOrDefault("Cycle", "Daily"),
                report.Goal,
                vm.Config.GetValueOrDefault("Currency", "USD"),
                vm.Config.GetValueOrDefault("Target", "500"),
                onEditGoal: () => vm.Navigate("Settings"));
            Grid.SetColumn(goalCard, 1);
            hero.Children.Add(goalCard);
            stack.Children.Add(hero);

            if (report.Summary is { Length: 4 } summary)
            {
                stack.Children.Add(BuildSummaryStrip(summary, report.ReportZone));
            }

            stack.Children.Add(BuildMetricsGrid(report, ["Impressions", "Clicks", "CTR", "eCPM"], 4));
            stack.Children.Add(BuildAppList(vm, report, showAll: false));
            stack.Children.Add(BuildWeeklyActivity(vm, report));
            if (report.UnitRows is { Length: > 0 } unitRows)
            {
                stack.Children.Add(BuildUnitPerformance(unitRows));
            }
        }
        else
        {
            stack.Children.Add(BuildEarningsCard(vm, report));
            stack.Children.Add(BuildMetricsGrid(report,
                ["Impressions", "Clicks", "CTR", "eCPM", "Requests", "Match rate", "Show rate"], 4));

            if (!string.IsNullOrEmpty(vm.ReportDim) && report.Detail.Count > 0)
            {
                stack.Children.Add(BuildBreakdownTable(vm.ReportDim, report.Detail));
            }
        }

        return stack;
    }

    private static UIElement BuildReportControls(MainViewModel vm)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var sources = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var (value, label) in new[] { ("network", "Network"), ("mediation", "Mediation") })
        {
            var selected = vm.ReportKind == value;
            var btn = new Button
            {
                Content = label,
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 6, 16, 6),
                BorderThickness = new Thickness(selected ? 1 : 0),
                Background = selected
                    ? UiHelpers.ThemeBrush("PulseFilterActiveBg", Color.FromArgb(48, 22, 184, 145))
                    : new SolidColorBrush(Colors.Transparent)
            };
            var captured = value;
            btn.Click += (_, _) => vm.SetReportQuery(captured, vm.ReportDim);
            sources.Children.Add(btn);
        }
        var pill = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(4),
            Background = UiHelpers.ThemeBrush("PulseFilterPillBg", Color.FromArgb(166, 43, 47, 56)),
            BorderBrush = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Child = sources
        };
        row.Children.Add(pill);

        var dimItems = new (string Value, string Label)[]
        {
            ("", "None"),
            ("COUNTRY", "Country"),
            ("FORMAT", "Format"),
            ("AD_UNIT", "Ad unit")
        };
        var dimCombo = new ComboBox
        {
            Header = "Group by",
            MinWidth = 150,
            ItemsSource = dimItems.Select(x => x.Label).ToArray(),
            SelectedIndex = Math.Max(0, Array.FindIndex(dimItems, x => x.Value == vm.ReportDim))
        };
        dimCombo.SelectionChanged += (_, _) =>
        {
            if (dimCombo.SelectedIndex >= 0 && dimCombo.SelectedIndex < dimItems.Length)
            {
                vm.SetReportQuery(vm.ReportKind, dimItems[dimCombo.SelectedIndex].Value);
            }
        };
        Grid.SetColumn(dimCombo, 2);
        row.Children.Add(dimCombo);

        return row;
    }

    private static Border BuildEarningsCard(MainViewModel vm, Report report)
    {
        var box = new StackPanel { Spacing = 10 };

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(UiHelpers.SecondaryText("Estimated earnings", 14));
        var trendLabel = UiHelpers.SecondaryText($"{report.Trend.Length}-day trend", 12);
        Grid.SetColumn(trendLabel, 1);
        header.Children.Add(trendLabel);
        box.Children.Add(header);

        var valueRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        valueRow.Children.Add(new TextBlock
        {
            Text = report.Earnings,
            FontSize = 36,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        if (!string.IsNullOrEmpty(report.Growth) && report.Growth != "—")
        {
            valueRow.Children.Add(UiHelpers.CreateGrowthBadge(report.Growth));
        }
        box.Children.Add(valueRow);

        var endsYesterday = vm.Config.GetValueOrDefault("Period", "Today") is "Yesterday" or "7 days" or "30 days";
        box.Children.Add(new RevenueChartControl(
            report.Trend,
            report.ReportDay,
            endsYesterday,
            vm.Config.GetValueOrDefault("Currency", "USD"),
            height: 170));

        return UiHelpers.CreatePanel(box);
    }

    private static Border BuildSummaryStrip(string[] summary, string? reportZone)
    {
        var outer = new StackPanel { Spacing = 14 };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(UiHelpers.HeadingText("Total estimated earnings", 15));
        if (!string.IsNullOrWhiteSpace(reportZone))
        {
            var zone = UiHelpers.SecondaryText(reportZone, 12);
            Grid.SetColumn(zone, 1);
            head.Children.Add(zone);
        }
        outer.Children.Add(head);

        var titles = new[] { "Today so far", "Yesterday", "This month so far", "Last month" };
        var grid = new Grid { ColumnSpacing = 16 };
        for (var i = 0; i < 4; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var col = new StackPanel { Spacing = 4 };
            col.Children.Add(UiHelpers.SecondaryText(titles[i], 12.5));
            col.Children.Add(new TextBlock
            {
                Text = summary[i],
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(col, i);
            grid.Children.Add(col);
        }
        outer.Children.Add(grid);
        return UiHelpers.CreatePanel(outer);
    }

    private static Grid BuildMetricsGrid(Report report, string[] keys, int columns)
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        for (var c = 0; c < columns; c++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        }

        var rows = (int)Math.Ceiling(keys.Length / (double)columns);
        for (var r = 0; r < rows; r++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        var glyphs = new Dictionary<string, string>
        {
            ["Impressions"] = "\uE7B3",
            ["Clicks"] = "\uE8B0",
            ["CTR"] = "\uE9D9",
            ["eCPM"] = "\uE8C7",
            ["Requests"] = "\uE72A",
            ["Match rate"] = "\uE71B",
            ["Show rate"] = "\uE768"
        };

        for (var i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            var rawVal = report.Metrics.GetValueOrDefault(key, "—");
            var cardContent = new StackPanel { Spacing = 8 };
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
            labelRow.Children.Add(new FontIcon
            {
                Glyph = glyphs.GetValueOrDefault(key, "\uE9D2"),
                FontSize = 13,
                Foreground = new SolidColorBrush(UiHelpers.AvatarPalette[i % UiHelpers.AvatarPalette.Length])
            });
            labelRow.Children.Add(UiHelpers.SecondaryText(key, 12.5));
            cardContent.Children.Add(labelRow);
            cardContent.Children.Add(new TextBlock
            {
                Text = WidgetConfigHelper.FormatMetricValue(rawVal),
                FontSize = 21,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            var panel = UiHelpers.CreatePanel(cardContent, padding: 16);
            Grid.SetRow(panel, i / columns);
            Grid.SetColumn(panel, i % columns);
            grid.Children.Add(panel);
        }

        return grid;
    }

    private static Border BuildAppList(MainViewModel vm, Report report, bool showAll)
    {
        var box = new StackPanel { Spacing = 10 };
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(UiHelpers.HeadingText(showAll ? "App earnings" : "Top apps", 18));

        if (!showAll)
        {
            var viewAll = new HyperlinkButton { Content = "View all", Padding = new Thickness(4, 0, 4, 0) };
            viewAll.Click += (_, _) => vm.Navigate("Apps");
            Grid.SetColumn(viewAll, 1);
            header.Children.Add(viewAll);
        }
        else
        {
            var options = vm.Spec.Groups["Top apps"]["Rank by"];
            var combo = new ComboBox
            {
                ItemsSource = options,
                SelectedItem = vm.Config.GetValueOrDefault("Rank by", "Earnings"),
                MinWidth = 140
            };
            combo.SelectionChanged += (_, _) =>
            {
                if (combo.SelectedItem is string val) vm.SetConfigValue("Rank by", val);
            };
            Grid.SetColumn(combo, 1);
            header.Children.Add(combo);
        }
        box.Children.Add(header);

        var rows = showAll ? report.Ranking : report.Ranking.Take(5).ToArray();
        if (rows.Length == 0)
        {
            box.Children.Add(UiHelpers.SecondaryText("No app activity for this period"));
            return UiHelpers.CreatePanel(box);
        }

        for (var i = 0; i < rows.Length; i++)
        {
            box.Children.Add(new Border
            {
                Height = 1,
                Background = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255))
            });

            var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            row.Children.Add(UiHelpers.SecondaryText($"{i + 1}", 13));

            var appName = rows[i][0];
            var initial = string.IsNullOrEmpty(appName) ? "?" : appName[..1].ToUpperInvariant();
            var avatar = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(UiHelpers.AvatarPalette[i % UiHelpers.AvatarPalette.Length]),
                Child = new TextBlock
                {
                    Text = initial,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Grid.SetColumn(avatar, 1);
            row.Children.Add(avatar);

            var nameBlock = new TextBlock
            {
                Text = appName,
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            ToolTipService.SetToolTip(nameBlock, appName);
            Grid.SetColumn(nameBlock, 2);
            row.Children.Add(nameBlock);

            var valBlock = new TextBlock
            {
                Text = rows[i][1],
                FontSize = 14,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(valBlock, 3);
            row.Children.Add(valBlock);

            box.Children.Add(row);
        }

        return UiHelpers.CreatePanel(box);
    }

    private static UIElement BuildWeeklyActivity(MainViewModel vm, Report report)
    {
        if (report.Weekly is not { Length: 2 } weeks || report.Series is not { Length: 14 } days)
        {
            return new Border();
        }

        var currency = vm.Config.GetValueOrDefault("Currency", "USD");
        var titles = new[] { "Estimated earnings", "Requests", "Impressions", "Match rate", "eCPM", "Clicks" };

        string Format(double? val, int index)
        {
            if (val is not double v) return "—";
            return index switch
            {
                0 or 4 => $"{currency} {v:N2}",
                3 => $"{v:N2}%",
                _ => $"{v:N0}"
            };
        }

        var box = new StackPanel { Spacing = 14 };
        box.Children.Add(UiHelpers.HeadingText("Ads activity", 18));

        var legend = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        legend.Children.Add(LegendDot("Last 7 full days", UiHelpers.TealColor));
        legend.Children.Add(LegendDot("Previous 7 days", Color.FromArgb(140, 140, 150, 165)));
        box.Children.Add(legend);

        var grid = new Grid { ColumnSpacing = 28, RowSpacing = 18 };
        for (var c = 0; c < 3; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var i = 0; i < titles.Length; i++)
        {
            var cell = new Grid { ColumnSpacing = 10 };
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Spacing = 3 };
            left.Children.Add(UiHelpers.SecondaryText(titles[i], 12.5));
            left.Children.Add(new TextBlock
            {
                Text = Format(weeks[0][i], i),
                FontSize = 19,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (weeks[0][i] is double now && weeks[1][i] is double old && old > 0)
            {
                var diff = (now / old - 1) * 100;
                left.Children.Add(new TextBlock
                {
                    Text = $"{(diff >= 0 ? "+" : "")}{diff:N1}%",
                    FontSize = 12.5,
                    Foreground = UiHelpers.ThemeBrush(diff < 0 ? "PulseLossBrush" : "PulseGainBrush",
                        diff < 0 ? Colors.Red : Colors.Green)
                });
            }
            else
            {
                left.Children.Add(UiHelpers.SecondaryText("—", 12.5));
            }
            cell.Children.Add(left);

            var spark = new SparklineControl(days, i);
            spark.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(spark, 1);
            cell.Children.Add(spark);

            Grid.SetRow(cell, i / 3);
            Grid.SetColumn(cell, i % 3);
            grid.Children.Add(cell);
        }

        box.Children.Add(grid);
        return UiHelpers.CreatePanel(box);
    }

    private static StackPanel LegendDot(string label, Color color) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Children =
        {
            new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center },
            UiHelpers.SecondaryText(label, 12)
        }
    };

    private static Border BuildUnitPerformance(string[][] rows)
    {
        var box = new StackPanel { Spacing = 10 };
        box.Children.Add(UiHelpers.HeadingText("Ad unit performance", 18));
        box.Children.Add(UiHelpers.SecondaryText("Last 7 full days compared with the previous 7 days", 12.5));

        foreach (var item in rows)
        {
            box.Children.Add(new Border
            {
                Height = 1,
                Background = UiHelpers.ThemeBrush("PulsePanelBorder", Color.FromArgb(24, 255, 255, 255))
            });
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });

            row.Children.Add(new TextBlock { Text = item[0], TextTrimming = TextTrimming.CharacterEllipsis });
            var val = new TextBlock { Text = item[1], FontWeight = FontWeights.Medium };
            Grid.SetColumn(val, 1);
            row.Children.Add(val);

            var delta = new TextBlock
            {
                Text = item[2],
                HorizontalAlignment = HorizontalAlignment.Right,
                Foreground = item[2] == "—"
                    ? UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray)
                    : UiHelpers.ThemeBrush(item[2].StartsWith('-') ? "PulseLossBrush" : "PulseGainBrush",
                        item[2].StartsWith('-') ? Colors.Red : Colors.Green)
            };
            Grid.SetColumn(delta, 2);
            row.Children.Add(delta);
            box.Children.Add(row);
        }

        return UiHelpers.CreatePanel(box);
    }

    private static Border BuildBreakdownTable(string dim, Dictionary<string, string> detail)
    {
        var box = new StackPanel { Spacing = 8 };
        box.Children.Add(UiHelpers.HeadingText($"Breakdown by {dim.ToLowerInvariant().Replace('_', ' ')}", 16));
        foreach (var (key, value) in detail.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(new TextBlock { Text = key, TextTrimming = TextTrimming.CharacterEllipsis });
            var val = new TextBlock { Text = value, FontWeight = FontWeights.Medium };
            Grid.SetColumn(val, 1);
            row.Children.Add(val);
            box.Children.Add(row);
        }
        return UiHelpers.CreatePanel(box);
    }

    private static Border BuildEmptyState(string glyph, string title, string description) =>
        UiHelpers.CreatePanel(new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 48, 0, 48),
            Children =
            {
                new FontIcon
                {
                    Glyph = glyph,
                    FontSize = 32,
                    Foreground = UiHelpers.ThemeBrush("TextFillColorSecondaryBrush", Colors.Gray),
                    HorizontalAlignment = HorizontalAlignment.Center
                },
                new TextBlock { Text = title, FontSize = 18, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
                UiHelpers.SecondaryText(description, 13.5)
            }
        });
}
