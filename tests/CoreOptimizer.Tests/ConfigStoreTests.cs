using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class ConfigStoreTests
{
    [Fact]
    public void SaveAndLoad_PreservesAllRuleFieldsAndPreferences()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"coreoptimizer_cfg_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConfigStore(tempPath);
            var config = new AppConfig
            {
                Language = "en",
                Theme = AppThemePreference.Dark,
                ProcessSortBy = ProcessSortField.Gpu,
                UiScalePercent = 115,
                MinimizeToTrayOnClose = false,
                PollingIntervalMs = 500,
                MonitorHistorySeconds = 60,
                ShowSystemProcesses = true,
                SuppressHomogeneousCpuWarning = true,
                Rules =
                {
                    new ProcessRule
                    {
                        ExecutableName = "C:\\Program Files\\App\\MyGame.EXE",
                        DisplayName = "MyGame",
                        Preset = CorePreset.Custom,
                        CustomMask = 0b10101010UL,
                        EnforcementMode = EnforcementMode.SoftCpuSets,
                        Priority = OptionalPriority.High,
                        EnableEcoQoS = false,
                        IsEnabled = true
                    },
                    new ProcessRule
                    {
                        ExecutableName = "lsass.exe", // Protected - must be stripped
                        Preset = CorePreset.ECoresOnly
                    }
                }
            };

            store.Save(config);
            AppConfig reloaded = store.Load();

            Assert.Equal("en", reloaded.Language);
            Assert.Equal(AppThemePreference.Dark, reloaded.Theme);
            Assert.Equal(ProcessSortField.Gpu, reloaded.ProcessSortBy);
            Assert.Equal(115, reloaded.UiScalePercent);
            Assert.False(reloaded.MinimizeToTrayOnClose);
            Assert.Equal(500, reloaded.PollingIntervalMs);
            Assert.Equal(60, reloaded.MonitorHistorySeconds);
            Assert.True(reloaded.ShowSystemProcesses);
            Assert.True(reloaded.SuppressHomogeneousCpuWarning);
            Assert.Single(reloaded.Rules);

            ProcessRule rule = reloaded.Rules[0];
            Assert.Equal("mygame.exe", rule.ExecutableName);
            Assert.Equal(CorePreset.Custom, rule.Preset);
            Assert.Equal(0b10101010UL, rule.CustomMask);
            Assert.Equal(EnforcementMode.SoftCpuSets, rule.EnforcementMode);
            Assert.Equal(OptionalPriority.High, rule.Priority);
            Assert.False(rule.EnableEcoQoS);
        }
        finally
        {
            try { File.Delete(tempPath); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void UiScalePercent_DefaultsLegacyZeroAndClampsRange()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"coreoptimizer_scale_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConfigStore(tempPath);

            var legacyZero = new AppConfig { UiScalePercent = 0 };
            store.Save(legacyZero);
            Assert.Equal(100, store.Load().UiScalePercent);

            var tooSmall = new AppConfig { UiScalePercent = 50 };
            store.Save(tooSmall);
            Assert.Equal(80, store.Load().UiScalePercent);

            var tooLarge = new AppConfig { UiScalePercent = 160 };
            store.Save(tooLarge);
            Assert.Equal(120, store.Load().UiScalePercent);
        }
        finally
        {
            try { File.Delete(tempPath); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void MonitorHistorySeconds_NormalizesSupportedAndUnsupportedValues()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"coreoptimizer_hist_{Guid.NewGuid():N}.json");
        try
        {
            var store = new ConfigStore(tempPath);

            store.Save(new AppConfig { MonitorHistorySeconds = 30 });
            Assert.Equal(30, store.Load().MonitorHistorySeconds);

            store.Save(new AppConfig { MonitorHistorySeconds = 60 });
            Assert.Equal(60, store.Load().MonitorHistorySeconds);

            store.Save(new AppConfig { MonitorHistorySeconds = 0 });
            Assert.Equal(45, store.Load().MonitorHistorySeconds);

            store.Save(new AppConfig { MonitorHistorySeconds = 99 });
            Assert.Equal(45, store.Load().MonitorHistorySeconds);
        }
        finally
        {
            try { File.Delete(tempPath); } catch { /* ignore */ }
        }
    }

    [Fact]
    public void SharedPresetRule_AdaptsAcrossDifferentHybridCpus()
    {
        var desktopEntries = Enumerable.Range(0, 16)
            .Select(i => new RawCpuSetEntry((uint)(0x100 + i), 0, (byte)i, (byte)(i & ~1), 0, 0, 1, false))
            .Concat(Enumerable.Range(16, 8)
                .Select(i => new RawCpuSetEntry((uint)(0x100 + i), 0, (byte)i, (byte)i, 0, 0, 0, false)))
            .ToList();

        var lunarLakeEntries = Enumerable.Range(0, 4)
            .Select(i => new RawCpuSetEntry((uint)(0x100 + i), 0, (byte)i, (byte)i, 0, 0, 1, false))
            .Concat(Enumerable.Range(4, 4)
                .Select(i => new RawCpuSetEntry((uint)(0x100 + i), 0, (byte)i, (byte)i, 0, 0, 0, false)))
            .ToList();

        var desktop = CpuTopologyDetector.Analyze("13700K", desktopEntries);
        var laptop = CpuTopologyDetector.Analyze("Lunar Lake", lunarLakeEntries);

        var sharedRule = new ProcessRule
        {
            ExecutableName = "blender.exe",
            Preset = CorePreset.PCoresOnly
        };

        Assert.Equal(0xFFFFUL, desktop.ResolveMask(sharedRule.Preset));
        Assert.Equal(0x0FUL, laptop.ResolveMask(sharedRule.Preset));
    }
}
