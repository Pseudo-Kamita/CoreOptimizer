using System.Text.Json;
using System.Text.Json.Serialization;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;

namespace CoreOptimizer.Core.Services;

public sealed class ConfigStore
{
    private readonly object _sync = new();
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public string ConfigFilePath { get; }

    public ConfigStore(string? customConfigPath = null)
    {
        if (!string.IsNullOrWhiteSpace(customConfigPath))
        {
            ConfigFilePath = customConfigPath;
            return;
        }

        string? exeDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrEmpty(exeDir))
        {
            string portablePath = Path.Combine(exeDir, "config.json");
            if (File.Exists(portablePath))
            {
                ConfigFilePath = portablePath;
                return;
            }
        }

        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CoreOptimizer");
        ConfigFilePath = Path.Combine(appDataDir, "config.json");
    }

    public AppConfig Load()
    {
        lock (_sync)
        {
            if (!File.Exists(ConfigFilePath))
            {
                var fresh = new AppConfig();
                Save(fresh);
                return fresh;
            }

            try
            {
                string json = File.ReadAllText(ConfigFilePath);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                return Normalize(loaded ?? new AppConfig());
            }
            catch
            {
                // Keep backup of corrupted file if readable and return safe defaults
                try
                {
                    string backupPath = ConfigFilePath + ".bak";
                    File.Copy(ConfigFilePath, backupPath, overwrite: true);
                }
                catch
                {
                    // Ignore backup errors
                }

                return new AppConfig();
            }
        }
    }

    public void Save(AppConfig config)
    {
        lock (_sync)
        {
            AppConfig normalized = Normalize(config);
            string? dir = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(normalized, JsonOptions);
            string tempPath = ConfigFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, ConfigFilePath, overwrite: true);
        }
    }

    public void ExportToFile(string destinationPath, AppConfig config)
    {
        AppConfig normalized = Normalize(config);
        string? dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string json = JsonSerializer.Serialize(normalized, JsonOptions);
        File.WriteAllText(destinationPath, json);
    }

    public AppConfig ImportFromFile(string sourcePath)
    {
        string json = File.ReadAllText(sourcePath);
        var imported = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
            ?? throw new InvalidDataException("Invalid CoreOptimizer configuration file.");
        return Normalize(imported);
    }

    private static AppConfig Normalize(AppConfig config)
    {
        config.Language = string.Equals(config.Language, "en", StringComparison.OrdinalIgnoreCase)
            ? "en"
            : string.Equals(config.Language, "ko", StringComparison.OrdinalIgnoreCase)
                ? "ko"
                : AppConfig.DetectDefaultLanguage();

        config.PollingIntervalMs = Math.Clamp(config.PollingIntervalMs, 250, 10000);
        config.MonitorHistorySeconds = CpuMonitorService.NormalizeHistoryCapacity(config.MonitorHistorySeconds);
        config.UiScalePercent = config.UiScalePercent <= 0
            ? 100
            : Math.Clamp(config.UiScalePercent, 80, 120);

        var deduped = new Dictionary<string, ProcessRule>(StringComparer.OrdinalIgnoreCase);
        if (config.Rules is not null)
        {
            foreach (var rule in config.Rules)
            {
                string exe = ProcessProtectionList.NormalizeExeName(rule.ExecutableName);
                if (string.IsNullOrEmpty(exe) || ProcessProtectionList.IsProtected(exe))
                {
                    continue;
                }

                rule.ExecutableName = exe;
                if (string.IsNullOrWhiteSpace(rule.DisplayName))
                {
                    rule.DisplayName = Path.GetFileNameWithoutExtension(exe);
                }
                if (string.IsNullOrWhiteSpace(rule.Id))
                {
                    rule.Id = Guid.NewGuid().ToString("N");
                }

                deduped[exe] = rule;
            }
        }

        config.Rules = deduped.Values
            .OrderBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return config;
    }
}
