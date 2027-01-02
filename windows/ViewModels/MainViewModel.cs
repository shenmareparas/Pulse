using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Pulse.Core;
using Pulse.Services;

namespace Pulse.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly ReportService _reports = new();
    private readonly PreferencesStore _store = new();
    private CancellationTokenSource? _breakdownCts;
    private int _serial;
    private bool _started;
    private Dictionary<string, string> _previousConfig = new(StringComparer.Ordinal);

    public MainViewModel()
    {
        Spec = _store.LoadSpec();
        Preferences = _store.LoadPreferences();
        Config = _store.LoadDashboardConfig(Spec);
        foreach (var item in _store.LoadWidgets())
        {
            Widgets.Add(item);
        }
        DraftComponents = new WidgetComponents(Config.GetValueOrDefault("Parts", ""));
    }

    public StudioSpec Spec { get; }
    public DashboardPreferences Preferences { get; }
    public ObservableCollection<SavedWidget> Widgets { get; } = [];

    [ObservableProperty] private string _currentPage = "Overview";
    [ObservableProperty] private Dictionary<string, string> _config;
    [ObservableProperty] private Report _dashboardReport = new();
    [ObservableProperty] private Report? _breakdownReport;
    [ObservableProperty] private bool _isLoadingBreakdown;
    [ObservableProperty] private string _reportKind = "network";
    [ObservableProperty] private string _reportDim = "";
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private int? _editingIndex;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isConnecting;
    [ObservableProperty] private bool _previewDark = true;
    [ObservableProperty] private string _statusNotice = "";
    [ObservableProperty] private WidgetComponents _draftComponents;

    public event Action? StateChanged;
    public event Action? IntervalChanged;
    public event Action<int>? WidgetSaved;

    public bool IsCustomReport => ReportKind != "network" || (ReportDim != "" && ReportDim != "AD_UNIT");

    public bool ShowingProgress => IsBusy || (CurrentPage == "Reports" && IsLoadingBreakdown);

    public bool IsPrivacyOn => Config.GetValueOrDefault("Privacy", "Off") == "On";

    public string SettingsCurrency =>
        (IsEditing ? _previousConfig : Config).GetValueOrDefault("Currency", "USD");

    public Dictionary<string, string> WithSettingsCurrency(IDictionary<string, string> config)
    {
        var copy = WidgetConfigHelper.CloneConfig(config);
        copy["Currency"] = SettingsCurrency;
        return copy;
    }

    public int ActiveRefreshMinutes =>
        Config.GetValueOrDefault("Period", "Today") == "Today"
            ? Math.Max(1, Preferences.TodayRefreshMinutes)
            : int.TryParse(Config.GetValueOrDefault("Refresh", "30"), out var mins) ? Math.Max(1, mins) : 30;

    public Report CurrentReport
    {
        get
        {
            if (CurrentPage == "Reports" && IsCustomReport && !IsEditing)
            {
                return BreakdownReport ?? new Report
                {
                    Accounts = DashboardReport.Accounts,
                    Publishers = DashboardReport.Publishers,
                    PublisherLabels = DashboardReport.PublisherLabels,
                    Apps = DashboardReport.Apps
                };
            }
            return DashboardReport;
        }
    }

    public string Subtitle
    {
        get
        {
            if (IsConnecting) return "Waiting for Google…";
            if (!string.IsNullOrWhiteSpace(StatusNotice)) return StatusNotice;
            var status = CurrentReport.Status;
            if (string.IsNullOrWhiteSpace(status)) return ShowingProgress ? "Loading…" : "";
            return WidgetConfigHelper.FormatUpdatedTimestamp(status);
        }
    }

    public void Start()
    {
        if (_started) return;
        _started = true;
        _ = RefreshAsync("sync");
    }

    public void Navigate(string page)
    {
        if (CurrentPage == page) return;
        CurrentPage = page;
        if (page == "Reports" && IsCustomReport && BreakdownReport is null)
        {
            _ = LoadBreakdownAsync(force: false);
        }
        NotifyAll();
    }

    public void SetConfigValue(string key, string value, bool forceSync = false)
    {
        var oldValue = Config.GetValueOrDefault(key, "");
        if (oldValue == value) return;

        var oldConfig = WidgetConfigHelper.CloneConfig(Config);
        Config[key] = value;
        if (key == "Account" && !IsEditing)
        {
            Config["App"] = "All";
        }
        else if (key == "Account" && IsEditing)
        {
            Config["App"] = "All";
        }

        if (!IsEditing)
        {
            _store.SaveDashboardConfig(Config);
            if (key is "Period" or "Refresh") IntervalChanged?.Invoke();
        }

        var needsRefresh = forceSync || WidgetConfigHelper.HasReportAffectingChange(oldConfig, Config);
        NotifyAll();
        if (needsRefresh)
        {
            var op = forceSync || (!IsEditing && key == "Currency") ? "sync" : "read";
            _ = RefreshAsync(op);
        }
    }

    public void ClearFilters()
    {
        if (Config.GetValueOrDefault("Account", "All") == "All" &&
            Config.GetValueOrDefault("App", "All") == "All") return;

        Config["Account"] = "All";
        Config["App"] = "All";
        if (!IsEditing) _store.SaveDashboardConfig(Config);
        NotifyAll();
        _ = RefreshAsync("read");
    }

    public void TogglePrivacy()
    {
        SetConfigValue("Privacy", IsPrivacyOn ? "Off" : "On");
    }

    public void SetTodayRefreshMinutes(int minutes)
    {
        Preferences.TodayRefreshMinutes = minutes;
        _store.SavePreferences(Preferences);
        IntervalChanged?.Invoke();
        NotifyAll();
    }

    public PinnedDesktopWidget? GetPinnedWidget(int index) =>
        Preferences.PinnedWidgets.FirstOrDefault(p => p.Index == index);

    public PinnedDesktopWidget EnsurePinnedWidget(int index)
    {
        var existing = GetPinnedWidget(index);
        if (existing is not null) return existing;
        var created = new PinnedDesktopWidget { Index = index };
        Preferences.PinnedWidgets.Add(created);
        _store.SavePreferences(Preferences);
        return created;
    }

    public void UpdatePinnedWidget(int index, int? x, int? y, bool alwaysOnTop, bool locked)
    {
        var entry = EnsurePinnedWidget(index);
        entry.X = x;
        entry.Y = y;
        entry.AlwaysOnTop = alwaysOnTop;
        entry.Locked = locked;
        _store.SavePreferences(Preferences);
    }

    public void UnpinWidget(int index)
    {
        if (Preferences.PinnedWidgets.RemoveAll(p => p.Index == index) > 0)
        {
            _store.SavePreferences(Preferences);
        }
    }

    public void SetReportQuery(string kind, string dim)
    {
        if (ReportKind == kind && ReportDim == dim) return;
        ReportKind = kind;
        ReportDim = dim;
        NotifyAll();
        _ = LoadBreakdownAsync(force: false);
    }

    public async Task RefreshAsync(string op = "read", string id = "")
    {
        if (IsConnecting) return;

        StatusNotice = "";
        IsBusy = true;
        IsConnecting = op == "connect";
        var version = ++_serial;
        var requestConfig = WidgetConfigHelper.CloneConfig(Config);

        if (requestConfig.GetValueOrDefault("Privacy", "Off") == "On")
        {
            DashboardReport = new Report { Earnings = "••••" };
        }

        if (op == "read" && IsCustomReport && !IsEditing)
        {
            _ = LoadBreakdownAsync(force: false);
        }

        if (op is "remove" or "connect")
        {
            _breakdownCts?.Cancel();
            IsLoadingBreakdown = false;
            BreakdownReport = null;
        }

        const string source = "network";
        const string breakdown = "AD_UNIT";
        var includeEmails = !IsEditing;
        NotifyAll();

        try
        {
            if (op == "read")
            {
                await Task.Delay(90);
                if (version != _serial) return;
            }

            if (op == "sync" && DashboardReport.Trend.Length == 0 && requestConfig.GetValueOrDefault("Privacy", "Off") != "On")
            {
                try
                {
                    var cached = await _reports.RequestAsync(requestConfig, "read", "", source, breakdown, settings: includeEmails, dashboard: true);
                    if (version == _serial && cached.Trend.Length > 0)
                    {
                        DashboardReport = cached;
                        NotifyAll();
                    }
                }
                catch
                {
                    // Proceed to live sync below.
                }
            }

            var result = await _reports.RequestAsync(requestConfig, op, id, source, breakdown, settings: includeEmails, dashboard: true);
            if (op == "read" && version == _serial && result.Status == "No cached report")
            {
                result = await _reports.RequestAsync(requestConfig, "sync", "", source, breakdown, settings: includeEmails, dashboard: true);
            }

            if (version == _serial)
            {
                // Preserve cached report numbers if a sync failed and returned empty earnings.
                if (result.Status.Contains("failed", StringComparison.OrdinalIgnoreCase) &&
                    result.Trend.Length == 0 && DashboardReport.Trend.Length > 0)
                {
                    DashboardReport = DashboardReport with { Status = result.Status };
                }
                else
                {
                    DashboardReport = result;
                }

                if (op != "read" && IsCustomReport && !IsEditing)
                {
                    _ = LoadBreakdownAsync(force: true);
                }
            }

            if (op != "read" && version == _serial && !IsEditing)
            {
                await RefreshWidgetSnapshotsAsync(version, requestConfig.GetValueOrDefault("Currency", "USD"), op);
            }
        }
        catch
        {
            if (version == _serial)
            {
                DashboardReport = DashboardReport with { Status = "Reporting helper unavailable" };
            }
        }
        finally
        {
            if (version == _serial)
            {
                IsBusy = false;
                IsConnecting = false;
                NotifyAll();
            }
        }
    }

    public async Task LoadBreakdownAsync(bool force = false)
    {
        _breakdownCts?.Cancel();
        _breakdownCts = new CancellationTokenSource();
        var token = _breakdownCts.Token;

        IsLoadingBreakdown = false;
        if (!force) BreakdownReport = null;

        if (!IsCustomReport || IsEditing || IsPrivacyOn)
        {
            NotifyAll();
            return;
        }

        IsLoadingBreakdown = true;
        var source = ReportKind;
        var dim = ReportDim;
        var filters = WidgetConfigHelper.CloneConfig(Config);
        NotifyAll();

        try
        {
            var result = await _reports.RequestAsync(filters, force ? "sync" : "read", "", source, dim, settings: false, dashboard: true, token);
            if (!force && !token.IsCancellationRequested && result.Status == "No cached report")
            {
                result = await _reports.RequestAsync(filters, "sync", "", source, dim, settings: false, dashboard: true, token);
            }
            if (!token.IsCancellationRequested)
            {
                BreakdownReport = result;
            }
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer query.
        }
        catch
        {
            if (!token.IsCancellationRequested)
            {
                BreakdownReport = new Report { Status = "Report unavailable" };
            }
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                IsLoadingBreakdown = false;
                NotifyAll();
            }
        }
    }

    private async Task RefreshWidgetSnapshotsAsync(int version, string currency, string op)
    {
        var changed = false;
        for (var i = 0; i < Widgets.Count; i++)
        {
            if (version != _serial || i >= Widgets.Count) break;
            var item = Widgets[i];
            var effectiveConfig = WidgetConfigHelper.CloneConfig(item.Config);
            effectiveConfig["Currency"] = currency;
            var reuse = item.Config.GetValueOrDefault("Currency", "USD") == currency;
            try
            {
                var next = await _reports.RequestAsync(
                    effectiveConfig,
                    op == "sync" && !reuse ? "sync" : "read",
                    "",
                    "network",
                    "AD_UNIT",
                    settings: false,
                    dashboard: false);

                if (i < Widgets.Count && ReferenceEquals(Widgets[i], item))
                {
                    Widgets[i] = new SavedWidget(effectiveConfig, WidgetConfigHelper.StripSensitiveSnapshot(next));
                    changed = true;
                }
            }
            catch
            {
                // Preserve existing snapshot on failure.
            }
        }

        if (changed)
        {
            _store.SaveWidgets(Widgets);
        }
    }

    public async Task<Report> FetchFloatingReportAsync(Dictionary<string, string> widgetConfig)
    {
        var report = await _reports.RequestAsync(
            WithSettingsCurrency(widgetConfig), "sync", "", "network", "AD_UNIT", settings: false, dashboard: false);
        return WidgetConfigHelper.StripSensitiveSnapshot(report);
    }

    public void BeginEdit(Dictionary<string, string> draft, int? index = null)
    {
        _previousConfig = WidgetConfigHelper.CloneConfig(Config);
        EditingIndex = index;
        IsEditing = true;
        LoadDraft(draft);
        NotifyAll();
        _ = RefreshAsync("read");
    }

    public void LoadDraft(Dictionary<string, string> draft)
    {
        DraftComponents = new WidgetComponents(draft.GetValueOrDefault("Parts", ""));
        var copy = WidgetConfigHelper.CloneConfig(draft);
        copy["Parts"] = DraftComponents.Parts;
        copy["Currency"] = SettingsCurrency;
        Config = copy;
        NotifyAll();
    }

    public void UpdateDraftComponents(Action<WidgetComponents> mutate)
    {
        if (!IsEditing) return;
        mutate(DraftComponents);
        Config["Parts"] = DraftComponents.Parts;
        NotifyAll();
    }

    public void FinishEdit(bool save)
    {
        int? savedIndex = null;
        if (save)
        {
            var snapshot = WidgetConfigHelper.StripSensitiveSnapshot(DashboardReport);
            var item = new SavedWidget(WidgetConfigHelper.CloneConfig(Config), snapshot);
            if (EditingIndex is int i && i >= 0 && i < Widgets.Count)
            {
                Widgets[i] = item;
                savedIndex = i;
            }
            else
            {
                Widgets.Add(item);
                savedIndex = Widgets.Count - 1;
            }
            _store.SaveWidgets(Widgets);
        }

        IsEditing = false;
        EditingIndex = null;
        Config = _previousConfig;
        _store.SaveDashboardConfig(Config);
        NotifyAll();

        if (savedIndex is int idx) WidgetSaved?.Invoke(idx);
        _ = RefreshAsync(save ? "sync" : "read");
    }

    public void DeleteWidget(int index)
    {
        if (index < 0 || index >= Widgets.Count) return;
        Widgets.RemoveAt(index);
        _store.SaveWidgets(Widgets);
        Preferences.PinnedWidgets.RemoveAll(p => p.Index == index);
        foreach (var p in Preferences.PinnedWidgets)
        {
            if (p.Index > index) p.Index--;
        }
        _store.SavePreferences(Preferences);
        NotifyAll();
    }

    public void OpenWidgetDashboard(int index)
    {
        if (index < 0 || index >= Widgets.Count) return;
        var widget = Widgets[index];
        var next = WidgetConfigHelper.CloneConfig(widget.Config);
        next["Currency"] = SettingsCurrency;
        Config = next;
        _store.SaveDashboardConfig(Config);
        CurrentPage = Config.GetValueOrDefault("Destination", "Overview");
        IsEditing = false;
        EditingIndex = null;
        IntervalChanged?.Invoke();
        NotifyAll();
        _ = RefreshAsync("sync");
    }

    public void SetStatusNotice(string message)
    {
        StatusNotice = message;
        NotifyAll();
    }

    public void NotifyAll()
    {
        OnPropertyChanged(nameof(CurrentReport));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(ShowingProgress));
        OnPropertyChanged(nameof(IsPrivacyOn));
        OnPropertyChanged(nameof(IsCustomReport));
        OnPropertyChanged(nameof(ActiveRefreshMinutes));
        StateChanged?.Invoke();
    }
}
