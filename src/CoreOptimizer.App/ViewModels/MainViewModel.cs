using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using CoreOptimizer.App.Services;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace CoreOptimizer.App.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly ConfigStore _configStore;
    private readonly ProcessScannerService _processScanner;
    private readonly CpuMonitorService _cpuMonitor;
    private readonly DispatcherTimer _uiRefreshTimer;
    private readonly DispatcherTimer _toastTimer;

    private int _selectedTabIndex;
    private string _searchQuery = string.Empty;
    private bool _showSystemProcesses;
    private bool _showHomogeneousBanner;
    private bool _autostartEnabled;
    private bool _autostartAsAdmin;
    private bool _minimizeToTrayOnClose;
    private int _pollingIntervalMs;
    private int _monitorHistorySeconds;
    private string _currentLanguage;
    private AppThemePreference _themePreference;
    private ProcessSortField _selectedSortField;
    private int _uiScalePercent;
    private bool _isRunningListInteractionPaused;
    private bool _hasPendingReorderAfterPause;
    private DateTime _lastProcessScanUtc = DateTime.MinValue;

    private string _toastMessage = string.Empty;
    private bool _isToastVisible;
    private bool _isToastError;

    private string _totalCpuDisplay = "0%";
    private string _pCoreAvgDisplay = "0%";
    private string _eCoreAvgDisplay = "0%";
    private string _lpECoreAvgDisplay = "0%";
    private string _ccd0AvgDisplay = "0%";
    private string _ccd1AvgDisplay = "0%";
    private string _activeParkedDisplay = "-";

    private IReadOnlyList<double> _overviewPrimaryHistory = Array.Empty<double>();
    private IReadOnlyList<double>? _overviewSecondaryHistory;

    private List<RunningAppSummary> _latestRunningSummaries = new();

    public MainViewModel(
        CpuTopology topology,
        ConfigStore configStore,
        AppConfig config,
        RuleEngine ruleEngine)
    {
        Topology = topology;
        _configStore = configStore;
        Config = config;
        RuleEngine = ruleEngine;

        _monitorHistorySeconds = CpuMonitorService.NormalizeHistoryCapacity(config.MonitorHistorySeconds);
        _processScanner = new ProcessScannerService(topology.TotalLogicalProcessors);
        _cpuMonitor = new CpuMonitorService(topology, _monitorHistorySeconds);

        IsElevated = Win32ProcessApi.IsCurrentProcessElevated();
        _currentLanguage = config.Language;
        _themePreference = config.Theme;
        _selectedSortField = config.ProcessSortBy;
        _uiScalePercent = config.UiScalePercent;
        _showSystemProcesses = config.ShowSystemProcesses;
        _minimizeToTrayOnClose = config.MinimizeToTrayOnClose;
        _pollingIntervalMs = config.PollingIntervalMs;
        _showHomogeneousBanner = topology.ArchitectureKind == CpuArchitectureKind.Homogeneous;

        RefreshAutostartStateFromSystem();

        PresetOptions = new ObservableCollection<PresetOption>(
            topology.GetAvailablePresets().Select(p => new PresetOption(p)));
        UpdatePresetLabels();

        SortOptions = new ObservableCollection<SortOption>(new[]
        {
            new SortOption(ProcessSortField.Name),
            new SortOption(ProcessSortField.Memory),
            new SortOption(ProcessSortField.Cpu),
            new SortOption(ProcessSortField.Gpu)
        });
        UpdateSortLabels();

        CoreMonitorTiles = new ObservableCollection<CoreTileMonitorItem>(
            topology.LogicalProcessors.Select(lp => new CoreTileMonitorItem(lp)));

        foreach (var rule in config.Rules)
        {
            var item = new SavedRuleItem(rule, topology);
            item.EnabledToggled += OnRuleEnabledToggled;
            SavedRules.Add(item);
        }

        _uiRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _uiRefreshTimer.Tick += (_, _) => RefreshTick();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            IsToastVisible = false;
        };

        LocalizationService.LanguageChanged += OnLanguageChanged;
        ThemeService.ThemeChanged += OnThemeChanged;
    }

    public CpuTopology Topology { get; }
    public AppConfig Config { get; private set; }
    public RuleEngine RuleEngine { get; }
    public bool IsElevated { get; }
    public string ConfigFilePath => _configStore.ConfigFilePath;

    public string AppTitleWithAuthor => DeveloperInfo.AppTitleWithAuthor;
    public string AppByline => DeveloperInfo.AppByline;
    public string AppVersion => DeveloperInfo.Version;
    public string AppLicense => DeveloperInfo.License;
    public string GitHubUrl => DeveloperInfo.GitHubUrl;
    public string ContactEmail => DeveloperInfo.Email;
    public string WebsiteUrl => DeveloperInfo.WebsiteUrl;
    public bool HasWebsiteUrl => !string.IsNullOrWhiteSpace(WebsiteUrl);

    private readonly UpdateCheckService _updateCheckService = new();
    private UpdateCheckStatus _updateCheckStatus = UpdateCheckStatus.Idle;
    private string? _latestReleaseVersion;
    private string? _latestReleasePageUrl;
    private string? _latestDirectDownloadUrl;

    public bool CanCheckForUpdates => _updateCheckStatus != UpdateCheckStatus.Checking;
    public bool HasUpdateAvailable => _updateCheckStatus == UpdateCheckStatus.UpdateAvailable;
    public bool HasReleasePageUrl => HasUpdateAvailable && UpdateCheckService.IsSafeGitHubHttpsUrl(_latestReleasePageUrl);
    public bool HasDirectDownloadUrl => HasUpdateAvailable && UpdateCheckService.IsSafeGitHubHttpsUrl(_latestDirectDownloadUrl);
    public string LatestReleasePageUrl => _latestReleasePageUrl ?? string.Empty;
    public string LatestDirectDownloadUrl => _latestDirectDownloadUrl ?? string.Empty;

    public string UpdateStatusText => _updateCheckStatus switch
    {
        UpdateCheckStatus.Checking => LocalizationService.Get("UpdateStatusChecking"),
        UpdateCheckStatus.UpToDate => LocalizationService.Format(
            "UpdateStatusUpToDate",
            string.IsNullOrWhiteSpace(_latestReleaseVersion) ? DeveloperInfo.Version : _latestReleaseVersion),
        UpdateCheckStatus.UpdateAvailable => LocalizationService.Format(
            "UpdateStatusAvailable",
            _latestReleaseVersion ?? string.Empty),
        UpdateCheckStatus.Error => LocalizationService.Get("UpdateStatusError"),
        _ => LocalizationService.Get("UpdateStatusIdle")
    };

    public MediaBrush UpdateStatusForeground => _updateCheckStatus switch
    {
        UpdateCheckStatus.UpdateAvailable => ThemeBrushHelper.Resolve("BrushAccentText", MediaColor.FromRgb(37, 99, 235)),
        UpdateCheckStatus.Error => ThemeBrushHelper.Resolve("BrushRedText", MediaColor.FromRgb(220, 38, 38)),
        _ => ThemeBrushHelper.Resolve("BrushTextMuted", MediaColor.FromRgb(100, 116, 139))
    };

    public System.Windows.FontWeight UpdateStatusFontWeight => _updateCheckStatus == UpdateCheckStatus.UpdateAvailable
        ? System.Windows.FontWeights.SemiBold
        : System.Windows.FontWeights.Normal;

    public async Task CheckForUpdatesAsync()
    {
        if (_updateCheckStatus == UpdateCheckStatus.Checking)
        {
            return;
        }

        _updateCheckStatus = UpdateCheckStatus.Checking;
        _latestReleaseVersion = null;
        _latestReleasePageUrl = null;
        _latestDirectDownloadUrl = null;
        NotifyUpdateCheckChanged();

        var result = await _updateCheckService.CheckLatestReleaseAsync(
            DeveloperInfo.GitHubOwner,
            DeveloperInfo.GitHubRepo,
            DeveloperInfo.Version);

        _updateCheckStatus = result.Status;
        _latestReleaseVersion = result.LatestVersion;
        _latestReleasePageUrl = result.ReleasePageUrl;
        _latestDirectDownloadUrl = result.DirectDownloadUrl;
        NotifyUpdateCheckChanged();
    }

    private void NotifyUpdateCheckChanged()
    {
        OnPropertyChanged(nameof(CanCheckForUpdates));
        OnPropertyChanged(nameof(HasUpdateAvailable));
        OnPropertyChanged(nameof(HasReleasePageUrl));
        OnPropertyChanged(nameof(HasDirectDownloadUrl));
        OnPropertyChanged(nameof(LatestReleasePageUrl));
        OnPropertyChanged(nameof(LatestDirectDownloadUrl));
        OnPropertyChanged(nameof(UpdateStatusText));
        OnPropertyChanged(nameof(UpdateStatusForeground));
        OnPropertyChanged(nameof(UpdateStatusFontWeight));
    }

    public ObservableCollection<PresetOption> PresetOptions { get; }
    public ObservableCollection<SortOption> SortOptions { get; }
    public ObservableCollection<RunningAppItem> RunningApps { get; } = new();
    public ObservableCollection<SavedRuleItem> SavedRules { get; } = new();
    public ObservableCollection<CoreTileMonitorItem> CoreMonitorTiles { get; }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                RebuildRunningAppsList(forceReorder: true);
            }
        }
    }

    public ProcessSortField SelectedSortField
    {
        get => _selectedSortField;
        set
        {
            if (SetProperty(ref _selectedSortField, value))
            {
                Config.ProcessSortBy = value;
                _configStore.Save(Config);
                RebuildRunningAppsList(forceReorder: true);
            }
        }
    }

    public bool IsRunningListInteractionPaused
    {
        get => _isRunningListInteractionPaused;
        set
        {
            if (SetProperty(ref _isRunningListInteractionPaused, value))
            {
                if (!value && _hasPendingReorderAfterPause)
                {
                    _hasPendingReorderAfterPause = false;
                    RebuildRunningAppsList(forceReorder: true);
                }
            }
        }
    }

    public bool ShowSystemProcesses
    {
        get => _showSystemProcesses;
        set
        {
            if (SetProperty(ref _showSystemProcesses, value))
            {
                Config.ShowSystemProcesses = value;
                _configStore.Save(Config);
                RebuildRunningAppsList(forceReorder: true);
            }
        }
    }

    public bool ShowHomogeneousBanner
    {
        get => _showHomogeneousBanner;
        set => SetProperty(ref _showHomogeneousBanner, value);
    }

    public bool AutostartEnabled
    {
        get => _autostartEnabled;
        private set => SetProperty(ref _autostartEnabled, value);
    }

    public bool AutostartAsAdmin
    {
        get => _autostartAsAdmin;
        private set => SetProperty(ref _autostartAsAdmin, value);
    }

    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set
        {
            if (SetProperty(ref _minimizeToTrayOnClose, value))
            {
                Config.MinimizeToTrayOnClose = value;
                _configStore.Save(Config);
            }
        }
    }

    public int PollingIntervalMs
    {
        get => _pollingIntervalMs;
        set
        {
            int clamped = Math.Clamp(value, 250, 10000);
            if (SetProperty(ref _pollingIntervalMs, clamped))
            {
                Config.PollingIntervalMs = clamped;
                _configStore.Save(Config);
                RuleEngine.SetPollingInterval(clamped);
                OnPropertyChanged(nameof(IsPollingFast));
                OnPropertyChanged(nameof(IsPollingBalanced));
                OnPropertyChanged(nameof(IsPollingLight));
            }
        }
    }

    public bool IsPollingFast
    {
        get => _pollingIntervalMs <= 500;
        set { if (value) PollingIntervalMs = 500; }
    }

    public bool IsPollingBalanced
    {
        get => _pollingIntervalMs > 500 && _pollingIntervalMs <= 1250;
        set { if (value) PollingIntervalMs = 1000; }
    }

    public bool IsPollingLight
    {
        get => _pollingIntervalMs > 1250;
        set { if (value) PollingIntervalMs = 2000; }
    }

    public int MonitorHistorySeconds
    {
        get => _monitorHistorySeconds;
        set
        {
            int normalized = CpuMonitorService.NormalizeHistoryCapacity(value);
            if (SetProperty(ref _monitorHistorySeconds, normalized))
            {
                Config.MonitorHistorySeconds = normalized;
                _configStore.Save(Config);

                _cpuMonitor.SetHistoryCapacity(normalized);
                OverviewPrimaryHistory = Array.Empty<double>();
                OverviewSecondaryHistory = (HasHybridTopology || IsMultiCcd) ? Array.Empty<double>() : null;
                foreach (var tile in CoreMonitorTiles)
                {
                    tile.History = Array.Empty<double>();
                }

                OnPropertyChanged(nameof(IsMonitorHistory30));
                OnPropertyChanged(nameof(IsMonitorHistory45));
                OnPropertyChanged(nameof(IsMonitorHistory60));
                OnPropertyChanged(nameof(MonitorHistoryBadgeText));
            }
        }
    }

    public bool IsMonitorHistory30
    {
        get => _monitorHistorySeconds == 30;
        set { if (value) MonitorHistorySeconds = 30; }
    }

    public bool IsMonitorHistory45
    {
        get => _monitorHistorySeconds == 45;
        set { if (value) MonitorHistorySeconds = 45; }
    }

    public bool IsMonitorHistory60
    {
        get => _monitorHistorySeconds == 60;
        set { if (value) MonitorHistorySeconds = 60; }
    }

    public string MonitorHistoryBadgeText => LocalizationService.Format("MonitorWindowBadgeFormat", _monitorHistorySeconds);

    public AppThemePreference ThemePreference
    {
        get => _themePreference;
        set
        {
            if (SetProperty(ref _themePreference, value))
            {
                Config.Theme = value;
                _configStore.Save(Config);
                ThemeService.ApplyTheme(value);
                OnPropertyChanged(nameof(IsThemeSystem));
                OnPropertyChanged(nameof(IsThemeLight));
                OnPropertyChanged(nameof(IsThemeDark));
            }
        }
    }

    public bool IsThemeSystem
    {
        get => _themePreference == AppThemePreference.System;
        set { if (value) ThemePreference = AppThemePreference.System; }
    }

    public bool IsThemeLight
    {
        get => _themePreference == AppThemePreference.Light;
        set { if (value) ThemePreference = AppThemePreference.Light; }
    }

    public bool IsThemeDark
    {
        get => _themePreference == AppThemePreference.Dark;
        set { if (value) ThemePreference = AppThemePreference.Dark; }
    }

    public int UiScalePercent
    {
        get => _uiScalePercent;
        set
        {
            int clamped = Math.Clamp(value, 80, 120);
            if (SetProperty(ref _uiScalePercent, clamped))
            {
                Config.UiScalePercent = clamped;
                _configStore.Save(Config);
                ThemeService.ApplyUiScale(clamped);
                OnPropertyChanged(nameof(UiScaleDisplay));
            }
        }
    }

    public string UiScaleDisplay => $"{_uiScalePercent}%";

    public void ResetUiScale()
    {
        UiScalePercent = 100;
    }

    public string CurrentLanguage
    {
        get => _currentLanguage;
        set
        {
            string normalized = string.Equals(value, "en", StringComparison.OrdinalIgnoreCase) ? "en" : "ko";
            if (SetProperty(ref _currentLanguage, normalized))
            {
                Config.Language = normalized;
                _configStore.Save(Config);
                LocalizationService.ApplyLanguage(normalized);
                OnPropertyChanged(nameof(IsKorean));
                OnPropertyChanged(nameof(IsEnglish));
            }
        }
    }

    public bool IsKorean
    {
        get => string.Equals(_currentLanguage, "ko", StringComparison.OrdinalIgnoreCase);
        set { if (value) CurrentLanguage = "ko"; }
    }

    public bool IsEnglish
    {
        get => string.Equals(_currentLanguage, "en", StringComparison.OrdinalIgnoreCase);
        set { if (value) CurrentLanguage = "en"; }
    }

    public string AdminButtonText => IsElevated
        ? LocalizationService.Get("BtnDropAdmin")
        : LocalizationService.Get("BtnRestartAsAdmin");

    public string AdminButtonTooltip => IsElevated
        ? LocalizationService.Get("TooltipIsAdmin")
        : LocalizationService.Get("TooltipNotAdmin");

    public MediaBrush AdminButtonBackground => IsElevated
        ? ThemeBrushHelper.Resolve("BrushGreenTint", MediaColor.FromRgb(231, 246, 238))
        : ThemeBrushHelper.Resolve("BrushAmberTint", MediaColor.FromRgb(254, 243, 225));

    public MediaBrush AdminButtonBorder => IsElevated
        ? ThemeBrushHelper.Resolve("BrushGreenBorder", MediaColor.FromRgb(181, 226, 202))
        : ThemeBrushHelper.Resolve("BrushAmberBorder", MediaColor.FromRgb(247, 217, 164));

    public MediaBrush AdminButtonForeground => IsElevated
        ? ThemeBrushHelper.Resolve("BrushGreenText", MediaColor.FromRgb(15, 123, 71))
        : ThemeBrushHelper.Resolve("BrushAmberText", MediaColor.FromRgb(154, 91, 0));

    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetProperty(ref _toastMessage, value);
    }

    public bool IsToastVisible
    {
        get => _isToastVisible;
        private set => SetProperty(ref _isToastVisible, value);
    }

    public bool IsToastError
    {
        get => _isToastError;
        private set => SetProperty(ref _isToastError, value);
    }

    public bool HasRunningApps => RunningApps.Count > 0;
    public bool HasSavedRules => SavedRules.Count > 0;
    public int RunningCount => RunningApps.Count;
    public int SavedCount => SavedRules.Count;

    public bool HasHybridTopology => Topology.ArchitectureKind == CpuArchitectureKind.Hybrid;
    public bool HasECores => HasHybridTopology && Topology.HasECores;
    public bool HasLpECores => Topology.HasLpECores;
    public bool IsMultiCcd => Topology.ArchitectureKind == CpuArchitectureKind.MultiCcd;

    public string CpuHeaderSummary => Topology.FormatHeaderSummary();

    public string PrimaryHybridLabel => LocalizationService.Get(
        Topology.IsAmdHybrid ? "MonitorZenCoreAvg" : "MonitorPCoreAvg");

    public string SecondaryHybridLabel => LocalizationService.Get(
        Topology.IsAmdHybrid ? "MonitorZenCCoreAvg" : "MonitorECoreAvg");

    public string OverviewPrimaryLegend => PrimaryHybridLabel;

    public string OverviewSecondaryLegend
    {
        get
        {
            if (Topology.IsAmdHybrid)
            {
                return LocalizationService.Get("MonitorZenCCoreAvg");
            }
            if (!Topology.HasECores && Topology.HasLpECores)
            {
                return LocalizationService.Get("MonitorLpECoreAvg");
            }
            return LocalizationService.Get("MonitorECoreAvg");
        }
    }

    public string ArchitectureDisplay
    {
        get
        {
            if (Topology.ArchitectureKind == CpuArchitectureKind.Hybrid)
            {
                if (Topology.IsAmdHybrid) return LocalizationService.Get("ArchHybridAmd");
                if (Topology.IsIntelHybrid)
                {
                    if (Topology.HasLpECores && Topology.HasECores) return LocalizationService.Get("ArchHybrid3Tier");
                    if (Topology.HasLpECores) return LocalizationService.Get("ArchHybridPLpE");
                    return LocalizationService.Get("ArchHybrid");
                }
                return LocalizationService.Get("ArchHybridGeneric");
            }

            return Topology.ArchitectureKind switch
            {
                CpuArchitectureKind.MultiCcd => LocalizationService.Get("ArchMultiCcd"),
                _ => LocalizationService.Get("ArchHomogeneous")
            };
        }
    }

    public string TotalCpuDisplay
    {
        get => _totalCpuDisplay;
        private set => SetProperty(ref _totalCpuDisplay, value);
    }

    public string PCoreAvgDisplay
    {
        get => _pCoreAvgDisplay;
        private set => SetProperty(ref _pCoreAvgDisplay, value);
    }

    public string ECoreAvgDisplay
    {
        get => _eCoreAvgDisplay;
        private set => SetProperty(ref _eCoreAvgDisplay, value);
    }

    public string LpECoreAvgDisplay
    {
        get => _lpECoreAvgDisplay;
        private set => SetProperty(ref _lpECoreAvgDisplay, value);
    }

    public string Ccd0AvgDisplay
    {
        get => _ccd0AvgDisplay;
        private set => SetProperty(ref _ccd0AvgDisplay, value);
    }

    public string Ccd1AvgDisplay
    {
        get => _ccd1AvgDisplay;
        private set => SetProperty(ref _ccd1AvgDisplay, value);
    }

    public string ActiveParkedDisplay
    {
        get => _activeParkedDisplay;
        private set => SetProperty(ref _activeParkedDisplay, value);
    }

    public IReadOnlyList<double> OverviewPrimaryHistory
    {
        get => _overviewPrimaryHistory;
        private set => SetProperty(ref _overviewPrimaryHistory, value);
    }

    public IReadOnlyList<double>? OverviewSecondaryHistory
    {
        get => _overviewSecondaryHistory;
        private set => SetProperty(ref _overviewSecondaryHistory, value);
    }

    public MediaBrush OverviewPrimaryBrush => (HasHybridTopology || IsMultiCcd)
        ? ThemeBrushHelper.Resolve("BrushCoreP", MediaColor.FromRgb(75, 116, 160))
        : ThemeBrushHelper.Resolve("BrushAccent", MediaColor.FromRgb(0, 103, 192));

    public MediaBrush OverviewSecondaryBrush
    {
        get
        {
            if (IsMultiCcd) return ThemeBrushHelper.Resolve("BrushCoreCcd", MediaColor.FromRgb(109, 91, 208));
            if (HasHybridTopology && !Topology.HasECores && Topology.HasLpECores)
            {
                return ThemeBrushHelper.Resolve("BrushCoreLpE", MediaColor.FromRgb(180, 123, 43));
            }
            return ThemeBrushHelper.Resolve("BrushCoreE", MediaColor.FromRgb(72, 132, 123));
        }
    }

    public event Action<int>? ActiveRuleCountChanged;

    public void StartUiUpdates()
    {
        RefreshLiveState(forceProcessScan: true);
        if (!_uiRefreshTimer.IsEnabled)
        {
            _uiRefreshTimer.Start();
        }
    }

    public void PauseUiUpdates()
    {
        _uiRefreshTimer.Stop();
    }

    public void RefreshLiveState(bool forceProcessScan = true)
    {
        if (forceProcessScan || (DateTime.UtcNow - _lastProcessScanUtc).TotalSeconds >= 2.5)
        {
            _latestRunningSummaries = _processScanner.ScanGroupedApps();
            _lastProcessScanUtc = DateTime.UtcNow;
            RebuildRunningAppsList(forceReorder: forceProcessScan);
        }

        foreach (var saved in SavedRules)
        {
            saved.UpdateRuntimeStatus(RuleEngine.GetRuleRuntimeStatus(saved.ExecutableName));
        }

        CpuSnapshot cpu = _cpuMonitor.Sample();
        TotalCpuDisplay = $"{cpu.TotalUtilizationPercent:F1}%";
        PCoreAvgDisplay = $"{cpu.PCoreAveragePercent:F1}%";
        ECoreAvgDisplay = $"{cpu.ECoreAveragePercent:F1}%";
        LpECoreAvgDisplay = $"{cpu.LpECoreAveragePercent:F1}%";
        if (cpu.CcdAveragePercents.Count >= 2)
        {
            Ccd0AvgDisplay = $"{cpu.CcdAveragePercents[0]:F1}%";
            Ccd1AvgDisplay = $"{cpu.CcdAveragePercents[1]:F1}%";
        }
        ActiveParkedDisplay = $"{cpu.ActiveCount} / {cpu.ParkedCount}";

        if (HasHybridTopology)
        {
            OverviewPrimaryHistory = cpu.PCoreHistory;
            OverviewSecondaryHistory = cpu.ECoreHistory;
        }
        else if (IsMultiCcd && Topology.CcdCount >= 2)
        {
            OverviewPrimaryHistory = cpu.Ccd0History;
            OverviewSecondaryHistory = cpu.Ccd1History;
        }
        else
        {
            OverviewPrimaryHistory = cpu.TotalHistory;
            OverviewSecondaryHistory = null;
        }

        for (int i = 0; i < Math.Min(CoreMonitorTiles.Count, cpu.LogicalMetrics.Count); i++)
        {
            CoreMonitorTiles[i].UtilizationPercent = cpu.LogicalMetrics[i].UtilizationPercent;
            CoreMonitorTiles[i].IsParked = cpu.LogicalMetrics[i].IsParked;
            CoreMonitorTiles[i].History = cpu.LogicalMetrics[i].History;
        }
    }

    private void RefreshTick()
    {
        RefreshLiveState(forceProcessScan: false);
    }

    public void SaveNewRuleFromRunning(RunningAppItem runningItem)
    {
        ProcessRule newRule = runningItem.ToNewRule();
        UpsertRuleAndEnforce(newRule);
        ShowToast(LocalizationService.Format("ToastRuleSaved", newRule.DisplayName));
    }

    public void SaveExistingRule(SavedRuleItem ruleItem)
    {
        ProcessRule committed = ruleItem.CommitDraft();
        UpsertRuleAndEnforce(committed);
        ShowToast(LocalizationService.Format("ToastRuleSaved", committed.DisplayName));
    }

    public void AddManualExecutableRule(
        string executablePath,
        CorePreset preset,
        ulong customMask,
        EnforcementMode mode,
        OptionalPriority priority,
        bool? ecoQoS)
    {
        string exeName = ProcessProtectionList.NormalizeExeName(executablePath);
        if (string.IsNullOrEmpty(exeName) || ProcessProtectionList.IsProtected(exeName))
        {
            ShowToast(LocalizationService.Format("ToastActionFailed", exeName), isError: true);
            return;
        }

        var rule = new ProcessRule
        {
            Id = Guid.NewGuid().ToString("N"),
            ExecutableName = exeName,
            DisplayName = Path.GetFileNameWithoutExtension(exeName),
            ExecutablePath = File.Exists(executablePath) ? executablePath : null,
            Preset = preset,
            CustomMask = preset == CorePreset.Custom
                ? Topology.ResolveMask(CorePreset.Custom, customMask)
                : Topology.ResolveMask(preset),
            EnforcementMode = mode,
            Priority = priority,
            EnableEcoQoS = ecoQoS,
            IsEnabled = true,
            UpdatedAtUtc = DateTime.UtcNow
        };

        UpsertRuleAndEnforce(rule);
        ShowToast(LocalizationService.Format("ToastRuleSaved", rule.DisplayName));
    }

    public void DeleteRule(SavedRuleItem ruleItem)
    {
        bool hadEco = ruleItem.SavedRule.EnableEcoQoS.HasValue;
        bool hadPriority = ruleItem.SavedRule.Priority != OptionalPriority.Unchanged;

        Config.Rules.RemoveAll(r =>
            string.Equals(r.ExecutableName, ruleItem.ExecutableName, StringComparison.OrdinalIgnoreCase));
        _configStore.Save(Config);

        ruleItem.EnabledToggled -= OnRuleEnabledToggled;
        SavedRules.Remove(ruleItem);

        RuleEngine.ReplaceRules(Config.Rules);
        RuleEngine.RestoreProcessDefaults(ruleItem.ExecutableName, hadEco, hadPriority);

        NotifyCollectionCounts();
        RebuildRunningAppsList(forceReorder: true);
        ActiveRuleCountChanged?.Invoke(RuleEngine.ActiveRuleCount);
        ShowToast(LocalizationService.Format("ToastRuleDeleted", ruleItem.DisplayName));
    }

    public void ApplyAutostartPreference(bool enableAutostart, bool runAsAdmin)
    {
        try
        {
            if (!enableAutostart)
            {
                if (AutostartService.GetState().IsAdminScheduledTask && !IsElevated)
                {
                    if (!AutostartService.RequestElevatedHelper("--remove-admin-autostart"))
                    {
                        RefreshAutostartStateFromSystem();
                        return;
                    }
                }
                else
                {
                    AutostartService.Disable();
                }
            }
            else if (runAsAdmin)
            {
                if (IsElevated)
                {
                    AutostartService.EnableAdminScheduledTask();
                }
                else
                {
                    if (!AutostartService.RequestElevatedHelper("--install-admin-autostart"))
                    {
                        RefreshAutostartStateFromSystem();
                        return;
                    }
                }
            }
            else
            {
                if (AutostartService.GetState().IsAdminScheduledTask && !IsElevated)
                {
                    if (!AutostartService.RequestElevatedHelper("--remove-admin-autostart"))
                    {
                        RefreshAutostartStateFromSystem();
                        return;
                    }
                }
                AutostartService.EnableStandardUser();
            }

            RefreshAutostartStateFromSystem();
            ShowToast(LocalizationService.Get("ToastAutostartUpdated"));
        }
        catch (Exception ex)
        {
            RefreshAutostartStateFromSystem();
            ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }

    public void RefreshAutostartStateFromSystem()
    {
        AutostartState state = AutostartService.GetState();
        AutostartEnabled = state.IsEnabled;
        AutostartAsAdmin = state.IsAdminScheduledTask;
    }

    public void OpenConfigFolder()
    {
        try
        {
            string? dir = Path.GetDirectoryName(_configStore.ConfigFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = dir,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }

    public void ExportConfig(string filePath)
    {
        try
        {
            _configStore.ExportToFile(filePath, Config);
            ShowToast(LocalizationService.Get("ToastExportSuccess"));
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }

    public void ImportConfig(string filePath)
    {
        try
        {
            AppConfig imported = _configStore.ImportFromFile(filePath);
            imported.Language = Config.Language;
            imported.Theme = Config.Theme;
            Config = imported;
            _configStore.Save(Config);
            MonitorHistorySeconds = imported.MonitorHistorySeconds;

            foreach (var old in SavedRules)
            {
                old.EnabledToggled -= OnRuleEnabledToggled;
            }
            SavedRules.Clear();

            foreach (var rule in Config.Rules)
            {
                var item = new SavedRuleItem(rule, Topology);
                item.EnabledToggled += OnRuleEnabledToggled;
                SavedRules.Add(item);
            }

            RuleEngine.ReplaceRules(Config.Rules);
            RuleEngine.RunSinglePass();

            NotifyCollectionCounts();
            RefreshLiveState(forceProcessScan: true);
            ActiveRuleCountChanged?.Invoke(RuleEngine.ActiveRuleCount);
            ShowToast(LocalizationService.Get("ToastImportSuccess"));
        }
        catch (Exception ex)
        {
            ShowToast(LocalizationService.Format("ToastActionFailed", ex.Message), isError: true);
        }
    }

    public void SuppressHomogeneousWarningPermanently()
    {
        Config.SuppressHomogeneousCpuWarning = true;
        _configStore.Save(Config);
    }

    public void ShowToast(string message, bool isError = false)
    {
        ToastMessage = message;
        IsToastError = isError;
        IsToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void UpsertRuleAndEnforce(ProcessRule rule)
    {
        int idx = Config.Rules.FindIndex(r =>
            string.Equals(r.ExecutableName, rule.ExecutableName, StringComparison.OrdinalIgnoreCase));

        if (idx >= 0)
        {
            Config.Rules[idx] = rule.Clone();
        }
        else
        {
            Config.Rules.Add(rule.Clone());
        }

        _configStore.Save(Config);

        SavedRuleItem? existingItem = SavedRules.FirstOrDefault(r =>
            string.Equals(r.ExecutableName, rule.ExecutableName, StringComparison.OrdinalIgnoreCase));

        if (existingItem is not null)
        {
            existingItem.SyncFromSavedRule(rule);
        }
        else
        {
            var newItem = new SavedRuleItem(rule, Topology);
            newItem.EnabledToggled += OnRuleEnabledToggled;
            SavedRules.Add(newItem);
            existingItem = newItem;
        }

        RuleEngine.ReplaceRules(Config.Rules);
        var status = RuleEngine.ApplyRuleNow(rule);
        existingItem.UpdateRuntimeStatus(status);

        NotifyCollectionCounts();
        RebuildRunningAppsList(forceReorder: true);
        ActiveRuleCountChanged?.Invoke(RuleEngine.ActiveRuleCount);
    }

    private void OnRuleEnabledToggled(SavedRuleItem item)
    {
        int idx = Config.Rules.FindIndex(r =>
            string.Equals(r.ExecutableName, item.ExecutableName, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            Config.Rules[idx].IsEnabled = item.IsEnabled;
            Config.Rules[idx].UpdatedAtUtc = DateTime.UtcNow;
            _configStore.Save(Config);
        }

        RuleEngine.ReplaceRules(Config.Rules);

        if (item.IsEnabled)
        {
            var status = RuleEngine.ApplyRuleNow(item.SavedRule);
            item.UpdateRuntimeStatus(status);
            ShowToast(LocalizationService.Format("ToastRuleEnabled", item.DisplayName));
        }
        else
        {
            bool hadEco = item.SavedRule.EnableEcoQoS.HasValue;
            bool hadPriority = item.SavedRule.Priority != OptionalPriority.Unchanged;
            RuleEngine.RestoreProcessDefaults(item.ExecutableName, hadEco, hadPriority);
            item.UpdateRuntimeStatus(default);
            ShowToast(LocalizationService.Format("ToastRuleDisabled", item.DisplayName));
        }

        ActiveRuleCountChanged?.Invoke(RuleEngine.ActiveRuleCount);
    }

    private void RebuildRunningAppsList(bool forceReorder)
    {
        var summaryByExe = _latestRunningSummaries
            .ToDictionary(s => s.ExecutableName, StringComparer.OrdinalIgnoreCase);

        // When user hovers or interacts with a dropdown in the list, freeze row positions and update numbers in-place!
        if (!forceReorder && IsRunningListInteractionPaused && RunningApps.Count > 0)
        {
            foreach (var item in RunningApps)
            {
                if (summaryByExe.TryGetValue(item.ExecutableName, out var s))
                {
                    item.UpdateMetrics(s);
                }
            }
            _hasPendingReorderAfterPause = true;
            return;
        }

        var savedSet = SavedRules
            .Select(r => r.ExecutableName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string filter = SearchQuery.Trim();

        IEnumerable<RunningAppSummary> filteredQuery = _latestRunningSummaries
            .Where(app => !savedSet.Contains(app.ExecutableName))
            .Where(app => ShowSystemProcesses || !app.IsSystemProcess)
            .Where(app => string.IsNullOrEmpty(filter) ||
                          app.ExecutableName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                          app.DisplayName.Contains(filter, StringComparison.OrdinalIgnoreCase));

        IOrderedEnumerable<RunningAppSummary> ordered = SelectedSortField switch
        {
            ProcessSortField.Memory => filteredQuery
                .OrderByDescending(a => a.MemoryMb)
                .ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase),
            ProcessSortField.Cpu => filteredQuery
                .OrderByDescending(a => Math.Round(a.CpuPercent, 1))
                .ThenByDescending(a => a.MemoryMb)
                .ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase),
            ProcessSortField.Gpu => filteredQuery
                .OrderByDescending(a => Math.Round(a.GpuPercent, 1))
                .ThenByDescending(a => a.MemoryMb)
                .ThenBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase),
            _ => filteredQuery
                .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(a => a.ExecutableName, StringComparer.OrdinalIgnoreCase)
        };

        var filtered = ordered.ToList();
        var existingByExe = RunningApps.ToDictionary(x => x.ExecutableName, StringComparer.OrdinalIgnoreCase);
        var targetOrder = new List<RunningAppItem>(filtered.Count);

        foreach (var summary in filtered)
        {
            if (existingByExe.TryGetValue(summary.ExecutableName, out var existing))
            {
                existing.UpdateMetrics(summary);
                targetOrder.Add(existing);
            }
            else
            {
                targetOrder.Add(new RunningAppItem(summary, Topology));
            }
        }

        var targetExeSet = targetOrder.Select(x => x.ExecutableName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = RunningApps.Count - 1; i >= 0; i--)
        {
            if (!targetExeSet.Contains(RunningApps[i].ExecutableName))
            {
                RunningApps.RemoveAt(i);
            }
        }

        for (int i = 0; i < targetOrder.Count; i++)
        {
            RunningAppItem desired = targetOrder[i];
            int currentIndex = RunningApps.IndexOf(desired);
            if (currentIndex < 0)
            {
                RunningApps.Insert(i, desired);
            }
            else if (currentIndex != i)
            {
                RunningApps.Move(currentIndex, i);
            }
        }

        NotifyCollectionCounts();
    }

    private void NotifyCollectionCounts()
    {
        OnPropertyChanged(nameof(HasRunningApps));
        OnPropertyChanged(nameof(HasSavedRules));
        OnPropertyChanged(nameof(RunningCount));
        OnPropertyChanged(nameof(SavedCount));
    }

    private void OnLanguageChanged()
    {
        UpdatePresetLabels();
        UpdateSortLabels();
        foreach (var item in RunningApps)
        {
            item.RefreshLocalization();
        }
        foreach (var rule in SavedRules)
        {
            rule.RefreshLocalization();
        }
        OnPropertyChanged(nameof(ArchitectureDisplay));
        OnPropertyChanged(nameof(PrimaryHybridLabel));
        OnPropertyChanged(nameof(SecondaryHybridLabel));
        OnPropertyChanged(nameof(OverviewPrimaryLegend));
        OnPropertyChanged(nameof(OverviewSecondaryLegend));
        OnPropertyChanged(nameof(MonitorHistoryBadgeText));
        OnPropertyChanged(nameof(AdminButtonText));
        OnPropertyChanged(nameof(AdminButtonTooltip));
        OnPropertyChanged(nameof(UpdateStatusText));
    }

    private void OnThemeChanged()
    {
        foreach (var rule in SavedRules)
        {
            rule.RefreshTheme();
        }
        foreach (var tile in CoreMonitorTiles)
        {
            tile.RefreshTheme();
        }
        OnPropertyChanged(nameof(AdminButtonBackground));
        OnPropertyChanged(nameof(AdminButtonBorder));
        OnPropertyChanged(nameof(AdminButtonForeground));
        OnPropertyChanged(nameof(OverviewPrimaryBrush));
        OnPropertyChanged(nameof(OverviewSecondaryBrush));
        OnPropertyChanged(nameof(UpdateStatusForeground));
    }

    private void UpdatePresetLabels()
    {
        foreach (var option in PresetOptions)
        {
            option.Label = PresetDisplayHelper.GetPresetLabel(option.Preset, Topology);
        }
    }

    private void UpdateSortLabels()
    {
        foreach (var option in SortOptions)
        {
            option.Label = PresetDisplayHelper.GetSortLabel(option.Field);
        }
    }

    public void Dispose()
    {
        _uiRefreshTimer.Stop();
        _toastTimer.Stop();
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        ThemeService.ThemeChanged -= OnThemeChanged;
        foreach (var rule in SavedRules)
        {
            rule.EnabledToggled -= OnRuleEnabledToggled;
        }
        _processScanner.Dispose();
    }
}
