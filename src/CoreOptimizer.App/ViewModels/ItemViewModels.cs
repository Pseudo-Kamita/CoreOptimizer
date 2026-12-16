using System.Windows;
using System.Windows.Media;
using CoreOptimizer.App.Services;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Services;
using MediaBrush = System.Windows.Media.Brush;
using MediaColor = System.Windows.Media.Color;

namespace CoreOptimizer.App.ViewModels;

public sealed class PresetOption : ObservableObject
{
    private string _label = string.Empty;

    public PresetOption(CorePreset preset)
    {
        Preset = preset;
    }

    public CorePreset Preset { get; }

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public override string ToString() => Label;
}

public sealed class SortOption : ObservableObject
{
    private string _label = string.Empty;

    public SortOption(ProcessSortField field)
    {
        Field = field;
    }

    public ProcessSortField Field { get; }

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public override string ToString() => Label;
}

public static class PresetDisplayHelper
{
    public static string GetPresetLabel(CorePreset preset, CpuTopology? topology = null)
    {
        if (topology?.IsAmdHybrid == true)
        {
            switch (preset)
            {
                case CorePreset.PCoresOnly: return LocalizationService.Get("PresetZenCoresOnly");
                case CorePreset.PCoresPhysicalOnly: return LocalizationService.Get("PresetZenPhysicalOnly");
                case CorePreset.ECoresOnly: return LocalizationService.Get("PresetZenCCoresOnly");
            }
        }

        return preset switch
        {
            CorePreset.PCoresOnly => LocalizationService.Get("PresetPCoresOnly"),
            CorePreset.PCoresPhysicalOnly => LocalizationService.Get("PresetPCoresPhysicalOnly"),
            CorePreset.ECoresOnly => LocalizationService.Get("PresetECoresOnly"),
            CorePreset.LpECoresOnly => LocalizationService.Get("PresetLpECoresOnly"),
            CorePreset.Ccd0Only => LocalizationService.Get("PresetCcd0Only"),
            CorePreset.Ccd1Only => LocalizationService.Get("PresetCcd1Only"),
            CorePreset.PhysicalOnly => LocalizationService.Get("PresetPhysicalOnly"),
            CorePreset.AllCores => LocalizationService.Get("PresetAllCores"),
            CorePreset.Custom => LocalizationService.Get("PresetCustom"),
            _ => preset.ToString()
        };
    }

    public static string GetSortLabel(ProcessSortField field) => field switch
    {
        ProcessSortField.Name => LocalizationService.Get("SortByName"),
        ProcessSortField.Memory => LocalizationService.Get("SortByMemory"),
        ProcessSortField.Cpu => LocalizationService.Get("SortByCpu"),
        ProcessSortField.Gpu => LocalizationService.Get("SortByGpu"),
        _ => field.ToString()
    };

    public static string FormatAssignmentSummary(CpuTopology topology, CorePreset preset, ulong customMask)
    {
        ulong mask = topology.ResolveMask(preset, customMask);
        int count = CpuTopology.PopCount(mask);
        string ranges = CpuTopology.FormatMaskAsCoreRanges(mask);
        string presetLabel = GetPresetLabel(preset, topology);
        string countText = LocalizationService.Format("CoreCountFormat", count);
        return $"{presetLabel} · {countText} ({ranges})";
    }
}

internal static class ThemeBrushHelper
{
    public static MediaBrush Resolve(string key, MediaColor fallback)
    {
        if (System.Windows.Application.Current?.TryFindResource(key) is MediaBrush brush)
        {
            return brush;
        }
        var fb = new SolidColorBrush(fallback);
        fb.Freeze();
        return fb;
    }

    public static MediaBrush ResolveCoreAccent(LogicalProcessorInfo info) => info.CoreKind switch
    {
        CoreKind.Performance => Resolve("BrushCoreP", MediaColor.FromRgb(75, 116, 160)),
        CoreKind.Efficiency => Resolve("BrushCoreE", MediaColor.FromRgb(72, 132, 123)),
        CoreKind.LowPowerEfficiency => Resolve("BrushCoreLpE", MediaColor.FromRgb(180, 123, 43)),
        _ => info.CcdIndex > 0
            ? Resolve("BrushCoreCcd", MediaColor.FromRgb(109, 91, 208))
            : Resolve("BrushCoreP", MediaColor.FromRgb(75, 116, 160))
    };
}

public sealed class RunningAppItem : ObservableObject
{
    private readonly CpuTopology _topology;
    private int _instanceCount;
    private double _cpuPercent;
    private double _gpuPercent;
    private double _memoryMb;
    private CorePreset _selectedPreset;
    private ulong _customMask;
    private EnforcementMode _enforcementMode = EnforcementMode.HardAffinity;
    private OptionalPriority _priority = OptionalPriority.Unchanged;
    private bool? _enableEcoQoS;

    public RunningAppItem(RunningAppSummary summary, CpuTopology topology)
    {
        _topology = topology;
        ExecutableName = summary.ExecutableName;
        DisplayName = summary.DisplayName;
        ExecutablePath = summary.ExecutablePath;
        IsSystemProcess = summary.IsSystemProcess;
        Icon = IconCacheService.GetIconForExe(summary.ExecutableName, summary.ExecutablePath);
        _instanceCount = summary.InstanceCount;
        _cpuPercent = summary.CpuPercent;
        _gpuPercent = summary.GpuPercent;
        _memoryMb = summary.MemoryMb;
        _selectedPreset = topology.GetDefaultSuggestedPreset();
        _customMask = topology.ResolveMask(_selectedPreset);
    }

    public string ExecutableName { get; }
    public string DisplayName { get; }
    public string? ExecutablePath { get; }
    public bool IsSystemProcess { get; }
    public ImageSource? Icon { get; }

    public int InstanceCount
    {
        get => _instanceCount;
        private set
        {
            if (SetProperty(ref _instanceCount, value))
            {
                OnPropertyChanged(nameof(InstanceCountDisplay));
            }
        }
    }

    public double CpuPercent
    {
        get => _cpuPercent;
        private set
        {
            if (SetProperty(ref _cpuPercent, value))
            {
                OnPropertyChanged(nameof(CpuDisplay));
            }
        }
    }

    public double GpuPercent
    {
        get => _gpuPercent;
        private set
        {
            if (SetProperty(ref _gpuPercent, value))
            {
                OnPropertyChanged(nameof(GpuDisplay));
            }
        }
    }

    public double MemoryMb
    {
        get => _memoryMb;
        private set
        {
            if (SetProperty(ref _memoryMb, value))
            {
                OnPropertyChanged(nameof(MemoryDisplay));
            }
        }
    }

    public CorePreset SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (SetProperty(ref _selectedPreset, value))
            {
                if (value != CorePreset.Custom)
                {
                    _customMask = _topology.ResolveMask(value);
                }
                else if ((_customMask & _topology.AllCoresMask) == 0)
                {
                    _customMask = _topology.AllCoresMask;
                }
                OnPropertyChanged(nameof(CorePreviewText));
            }
        }
    }

    public ulong CustomMask
    {
        get => _customMask;
        set
        {
            if (SetProperty(ref _customMask, value))
            {
                OnPropertyChanged(nameof(CorePreviewText));
            }
        }
    }

    public EnforcementMode EnforcementMode
    {
        get => _enforcementMode;
        set
        {
            if (SetProperty(ref _enforcementMode, value))
            {
                OnPropertyChanged(nameof(ExtraBadgeText));
                OnPropertyChanged(nameof(HasExtraBadge));
            }
        }
    }

    public OptionalPriority Priority
    {
        get => _priority;
        set
        {
            if (SetProperty(ref _priority, value))
            {
                OnPropertyChanged(nameof(ExtraBadgeText));
                OnPropertyChanged(nameof(HasExtraBadge));
            }
        }
    }

    public bool? EnableEcoQoS
    {
        get => _enableEcoQoS;
        set
        {
            if (SetProperty(ref _enableEcoQoS, value))
            {
                OnPropertyChanged(nameof(ExtraBadgeText));
                OnPropertyChanged(nameof(HasExtraBadge));
            }
        }
    }

    public string InstanceCountDisplay => _instanceCount > 1 ? $"x{_instanceCount}" : "1";
    public string CpuDisplay => $"{_cpuPercent:F1}%";
    public string GpuDisplay => $"{_gpuPercent:F1}%";
    public string MemoryDisplay => _memoryMb >= 1024 ? $"{_memoryMb / 1024.0:F1} GB" : $"{_memoryMb:F0} MB";
    public string CorePreviewText => PresetDisplayHelper.FormatAssignmentSummary(_topology, _selectedPreset, _customMask);

    public bool HasExtraBadge =>
        EnforcementMode != EnforcementMode.HardAffinity ||
        Priority != OptionalPriority.Unchanged ||
        EnableEcoQoS.HasValue;

    public string ExtraBadgeText
    {
        get
        {
            var parts = new List<string>();
            if (EnforcementMode == EnforcementMode.SoftCpuSets) parts.Add("CPU Sets");
            if (Priority != OptionalPriority.Unchanged) parts.Add(Priority.ToString());
            if (EnableEcoQoS == true) parts.Add("EcoQoS");
            else if (EnableEcoQoS == false) parts.Add("EcoQoS Off");
            return string.Join(" · ", parts);
        }
    }

    public void UpdateMetrics(RunningAppSummary summary)
    {
        InstanceCount = summary.InstanceCount;
        CpuPercent = summary.CpuPercent;
        GpuPercent = summary.GpuPercent;
        MemoryMb = summary.MemoryMb;
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(CorePreviewText));
    }

    public ProcessRule ToNewRule()
    {
        return new ProcessRule
        {
            Id = Guid.NewGuid().ToString("N"),
            ExecutableName = ExecutableName,
            DisplayName = DisplayName,
            ExecutablePath = ExecutablePath,
            Preset = SelectedPreset,
            CustomMask = SelectedPreset == CorePreset.Custom
                ? _topology.ResolveMask(CorePreset.Custom, CustomMask)
                : _topology.ResolveMask(SelectedPreset),
            EnforcementMode = EnforcementMode,
            Priority = Priority,
            EnableEcoQoS = EnableEcoQoS,
            IsEnabled = true,
            UpdatedAtUtc = DateTime.UtcNow
        };
    }
}

public sealed class SavedRuleItem : ObservableObject
{
    private readonly CpuTopology _topology;
    private ProcessRule _savedRule;
    private bool _isEnabled;
    private CorePreset _selectedPreset;
    private ulong _customMask;
    private EnforcementMode _enforcementMode;
    private OptionalPriority _priority;
    private bool? _enableEcoQoS;
    private RuleRuntimeStatus _runtimeStatus;
    private bool _suppressEnableToggleNotification;

    public SavedRuleItem(ProcessRule rule, CpuTopology topology)
    {
        _topology = topology;
        _savedRule = rule.Clone();
        _isEnabled = rule.IsEnabled;
        _selectedPreset = rule.Preset;
        _customMask = rule.CustomMask != 0 ? rule.CustomMask : topology.ResolveMask(rule.Preset);
        _enforcementMode = rule.EnforcementMode;
        _priority = rule.Priority;
        _enableEcoQoS = rule.EnableEcoQoS;
        Icon = IconCacheService.GetIconForExe(rule.ExecutableName, rule.ExecutablePath);
    }

    public string Id => _savedRule.Id;
    public string ExecutableName => _savedRule.ExecutableName;
    public string DisplayName => _savedRule.DisplayName;
    public string? ExecutablePath => _savedRule.ExecutablePath;
    public ImageSource? Icon { get; }
    public ProcessRule SavedRule => _savedRule;

    public event Action<SavedRuleItem>? EnabledToggled;

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (SetProperty(ref _isEnabled, value))
            {
                _savedRule.IsEnabled = value;
                _savedRule.UpdatedAtUtc = DateTime.UtcNow;
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusBackground));
                OnPropertyChanged(nameof(StatusForeground));
                if (!_suppressEnableToggleNotification)
                {
                    EnabledToggled?.Invoke(this);
                }
            }
        }
    }

    public CorePreset SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (SetProperty(ref _selectedPreset, value))
            {
                if (value != CorePreset.Custom)
                {
                    _customMask = _topology.ResolveMask(value);
                }
                else if (_savedRule.Preset == CorePreset.Custom && _savedRule.CustomMask != 0)
                {
                    _customMask = _savedRule.CustomMask;
                }
                else if ((_customMask & _topology.AllCoresMask) == 0)
                {
                    _customMask = _topology.AllCoresMask;
                }
                NotifyRuleDraftChanged();
            }
        }
    }

    public ulong CustomMask
    {
        get => _customMask;
        set
        {
            if (SetProperty(ref _customMask, value))
            {
                NotifyRuleDraftChanged();
            }
        }
    }

    public EnforcementMode EnforcementMode
    {
        get => _enforcementMode;
        set
        {
            if (SetProperty(ref _enforcementMode, value))
            {
                NotifyRuleDraftChanged();
            }
        }
    }

    public OptionalPriority Priority
    {
        get => _priority;
        set
        {
            if (SetProperty(ref _priority, value))
            {
                NotifyRuleDraftChanged();
            }
        }
    }

    public bool? EnableEcoQoS
    {
        get => _enableEcoQoS;
        set
        {
            if (SetProperty(ref _enableEcoQoS, value))
            {
                NotifyRuleDraftChanged();
            }
        }
    }

    public bool IsDirty =>
        _selectedPreset != _savedRule.Preset ||
        (_selectedPreset == CorePreset.Custom && _customMask != _savedRule.CustomMask) ||
        _enforcementMode != _savedRule.EnforcementMode ||
        _priority != _savedRule.Priority ||
        _enableEcoQoS != _savedRule.EnableEcoQoS;

    public string AssignedCoresSummary =>
        PresetDisplayHelper.FormatAssignmentSummary(_topology, _selectedPreset, _customMask);

    public bool HasExtraBadge =>
        _enforcementMode != EnforcementMode.HardAffinity ||
        _priority != OptionalPriority.Unchanged ||
        _enableEcoQoS.HasValue;

    public string ExtraBadgeText
    {
        get
        {
            var parts = new List<string>();
            if (_enforcementMode == EnforcementMode.SoftCpuSets) parts.Add("CPU Sets");
            if (_priority != OptionalPriority.Unchanged) parts.Add(_priority.ToString());
            if (_enableEcoQoS == true) parts.Add("EcoQoS");
            else if (_enableEcoQoS == false) parts.Add("EcoQoS Off");
            return string.Join(" · ", parts);
        }
    }

    public string StatusText
    {
        get
        {
            if (!IsEnabled) return LocalizationService.Get("StatusDisabled");
            if (_runtimeStatus.RunningCount == 0) return LocalizationService.Get("StatusNotRunning");
            if (_runtimeStatus.AppliedCount > 0 && _runtimeStatus.AccessDeniedCount == 0)
            {
                return $"{LocalizationService.Get("StatusApplied")} ({_runtimeStatus.AppliedCount})";
            }
            if (_runtimeStatus.AccessDeniedCount > 0 && _runtimeStatus.AppliedCount == 0)
            {
                return LocalizationService.Get("StatusNeedsAdmin");
            }
            if (_runtimeStatus.AccessDeniedCount > 0)
            {
                return $"{LocalizationService.Get("StatusApplied")} ({_runtimeStatus.AppliedCount}/{_runtimeStatus.RunningCount})";
            }
            return LocalizationService.Get("StatusError");
        }
    }

    public MediaBrush StatusBackground
    {
        get
        {
            if (!IsEnabled || _runtimeStatus.RunningCount == 0)
                return ThemeBrushHelper.Resolve("BrushNeutralTint", MediaColor.FromRgb(236, 239, 243));
            if (_runtimeStatus.AppliedCount > 0 && _runtimeStatus.AccessDeniedCount == 0)
                return ThemeBrushHelper.Resolve("BrushGreenTint", MediaColor.FromRgb(231, 246, 238));
            if (_runtimeStatus.AccessDeniedCount > 0)
                return ThemeBrushHelper.Resolve("BrushAmberTint", MediaColor.FromRgb(254, 243, 225));
            return ThemeBrushHelper.Resolve("BrushRedTint", MediaColor.FromRgb(253, 236, 236));
        }
    }

    public MediaBrush StatusForeground
    {
        get
        {
            if (!IsEnabled || _runtimeStatus.RunningCount == 0)
                return ThemeBrushHelper.Resolve("BrushNeutralText", MediaColor.FromRgb(82, 82, 91));
            if (_runtimeStatus.AppliedCount > 0 && _runtimeStatus.AccessDeniedCount == 0)
                return ThemeBrushHelper.Resolve("BrushGreenText", MediaColor.FromRgb(15, 123, 71));
            if (_runtimeStatus.AccessDeniedCount > 0)
                return ThemeBrushHelper.Resolve("BrushAmberText", MediaColor.FromRgb(154, 91, 0));
            return ThemeBrushHelper.Resolve("BrushRedText", MediaColor.FromRgb(180, 35, 24));
        }
    }

    public void UpdateRuntimeStatus(RuleRuntimeStatus status)
    {
        _runtimeStatus = status;
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(StatusBackground));
        OnPropertyChanged(nameof(StatusForeground));
    }

    public ProcessRule CommitDraft()
    {
        _savedRule = new ProcessRule
        {
            Id = _savedRule.Id,
            ExecutableName = _savedRule.ExecutableName,
            DisplayName = _savedRule.DisplayName,
            ExecutablePath = _savedRule.ExecutablePath,
            Preset = _selectedPreset,
            CustomMask = _selectedPreset == CorePreset.Custom
                ? _topology.ResolveMask(CorePreset.Custom, _customMask)
                : _topology.ResolveMask(_selectedPreset),
            EnforcementMode = _enforcementMode,
            Priority = _priority,
            EnableEcoQoS = _enableEcoQoS,
            IsEnabled = _isEnabled,
            UpdatedAtUtc = DateTime.UtcNow
        };
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(AssignedCoresSummary));
        return _savedRule;
    }

    public void SyncFromSavedRule(ProcessRule rule)
    {
        _suppressEnableToggleNotification = true;
        try
        {
            _savedRule = rule.Clone();
            IsEnabled = rule.IsEnabled;
            _selectedPreset = rule.Preset;
            _customMask = rule.CustomMask != 0 ? rule.CustomMask : _topology.ResolveMask(rule.Preset);
            _enforcementMode = rule.EnforcementMode;
            _priority = rule.Priority;
            _enableEcoQoS = rule.EnableEcoQoS;
            OnPropertyChanged(nameof(SelectedPreset));
            OnPropertyChanged(nameof(CustomMask));
            OnPropertyChanged(nameof(EnforcementMode));
            OnPropertyChanged(nameof(Priority));
            OnPropertyChanged(nameof(EnableEcoQoS));
            NotifyRuleDraftChanged();
        }
        finally
        {
            _suppressEnableToggleNotification = false;
        }
    }

    public void RefreshLocalization()
    {
        OnPropertyChanged(nameof(AssignedCoresSummary));
        OnPropertyChanged(nameof(StatusText));
    }

    public void RefreshTheme()
    {
        OnPropertyChanged(nameof(StatusBackground));
        OnPropertyChanged(nameof(StatusForeground));
    }

    private void NotifyRuleDraftChanged()
    {
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(AssignedCoresSummary));
        OnPropertyChanged(nameof(HasExtraBadge));
        OnPropertyChanged(nameof(ExtraBadgeText));
    }
}

public sealed class CoreTileMonitorItem : ObservableObject
{
    private double _utilizationPercent;
    private bool _isParked;
    private IReadOnlyList<double> _history = Array.Empty<double>();
    private MediaBrush _accentBrush;

    public CoreTileMonitorItem(LogicalProcessorInfo info)
    {
        Info = info;
        _isParked = info.IsParked;
        _accentBrush = ThemeBrushHelper.ResolveCoreAccent(info);
    }

    public LogicalProcessorInfo Info { get; }
    public int LogicalProcessorIndex => Info.LogicalProcessorIndex;
    public string ShortTag => Info.ShortTag;

    public MediaBrush AccentBrush
    {
        get => _accentBrush;
        private set => SetProperty(ref _accentBrush, value);
    }

    public double UtilizationPercent
    {
        get => _utilizationPercent;
        set
        {
            if (SetProperty(ref _utilizationPercent, value))
            {
                OnPropertyChanged(nameof(UtilizationDisplay));
            }
        }
    }

    public string UtilizationDisplay => $"{_utilizationPercent:F0}%";

    public IReadOnlyList<double> History
    {
        get => _history;
        set => SetProperty(ref _history, value);
    }

    public bool IsParked
    {
        get => _isParked;
        set
        {
            if (SetProperty(ref _isParked, value))
            {
                OnPropertyChanged(nameof(ParkedVisibility));
                OnPropertyChanged(nameof(TileOpacity));
            }
        }
    }

    public Visibility ParkedVisibility => _isParked ? Visibility.Visible : Visibility.Collapsed;
    public double TileOpacity => _isParked ? 0.58 : 1.0;

    public void RefreshTheme()
    {
        AccentBrush = ThemeBrushHelper.ResolveCoreAccent(Info);
    }
}

public sealed class SelectableCoreTile : ObservableObject
{
    private bool _isSelected;

    public SelectableCoreTile(LogicalProcessorInfo info, bool isSelected)
    {
        Info = info;
        _isSelected = isSelected;
        AccentBrush = ThemeBrushHelper.ResolveCoreAccent(info);
    }

    public LogicalProcessorInfo Info { get; }
    public int LogicalProcessorIndex => Info.LogicalProcessorIndex;
    public string ShortTag => Info.ShortTag;
    public bool IsSmtSibling => Info.IsSmtSibling;
    public MediaBrush AccentBrush { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
