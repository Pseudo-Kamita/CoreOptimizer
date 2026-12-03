using System.Globalization;
using System.Text.Json.Serialization;

namespace CoreOptimizer.Core.Models;

public enum AppThemePreference
{
    System,
    Light,
    Dark
}

public enum ProcessSortField
{
    Name,
    Memory,
    Cpu,
    Gpu
}

public enum EnforcementMode
{
    HardAffinity,
    SoftCpuSets
}

public enum OptionalPriority
{
    Unchanged,
    Idle,
    BelowNormal,
    Normal,
    AboveNormal,
    High
}

public sealed class ProcessRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string ExecutableName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public CorePreset Preset { get; set; } = CorePreset.PCoresOnly;
    public ulong CustomMask { get; set; }
    public EnforcementMode EnforcementMode { get; set; } = EnforcementMode.HardAffinity;
    public OptionalPriority Priority { get; set; } = OptionalPriority.Unchanged;
    public bool? EnableEcoQoS { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ProcessRule Clone() => new()
    {
        Id = Id,
        ExecutableName = ExecutableName,
        DisplayName = DisplayName,
        ExecutablePath = ExecutablePath,
        Preset = Preset,
        CustomMask = CustomMask,
        EnforcementMode = EnforcementMode,
        Priority = Priority,
        EnableEcoQoS = EnableEcoQoS,
        IsEnabled = IsEnabled,
        UpdatedAtUtc = UpdatedAtUtc
    };
}

public sealed class AppConfig
{
    public int SchemaVersion { get; set; } = 1;
    public string Language { get; set; } = DetectDefaultLanguage();
    public AppThemePreference Theme { get; set; } = AppThemePreference.System;
    public ProcessSortField ProcessSortBy { get; set; } = ProcessSortField.Name;
    public int UiScalePercent { get; set; } = 100;
    public bool MinimizeToTrayOnClose { get; set; } = true;
    public int PollingIntervalMs { get; set; } = 1000;
    public int MonitorHistorySeconds { get; set; } = 45;
    public bool ShowSystemProcesses { get; set; } = false;
    public bool SuppressHomogeneousCpuWarning { get; set; } = false;
    public List<ProcessRule> Rules { get; set; } = new();

    public static string DetectDefaultLanguage()
    {
        string twoLetter = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return string.Equals(twoLetter, "ko", StringComparison.OrdinalIgnoreCase) ? "ko" : "en";
    }
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppConfig))]
internal partial class AppConfigJsonContext : JsonSerializerContext
{
}
