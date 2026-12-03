using System.Diagnostics;
using CoreOptimizer.Core.Models;
using CoreOptimizer.Core.Native;
using CoreOptimizer.Core.Services;
using Xunit;

namespace CoreOptimizer.Tests;

public sealed class RuleEngineIntegrationTests
{
    [Fact]
    public async Task RuleEngine_EnforcesECoresAndPCoresAndRestoresDefaults()
    {
        CpuTopology topology = CpuTopologyDetector.Detect();
        ulong allMask = topology.AllCoresMask;
        bool isHybrid = topology.ArchitectureKind == CpuArchitectureKind.Hybrid;

        CorePreset firstPreset;
        ulong firstCustomMask = 0;
        ulong firstExpectedMask;

        CorePreset secondPreset;
        ulong secondCustomMask = 0;
        ulong secondExpectedMask;

        if (isHybrid)
        {
            firstPreset = CorePreset.ECoresOnly;
            firstExpectedMask = topology.ResolveMask(CorePreset.ECoresOnly);
            secondPreset = CorePreset.PCoresOnly;
            secondExpectedMask = topology.ResolveMask(CorePreset.PCoresOnly);
            Assert.NotEqual(firstExpectedMask, secondExpectedMask);
        }
        else if (topology.TotalLogicalProcessors >= 2)
        {
            firstPreset = CorePreset.Custom;
            firstCustomMask = 1UL;
            firstExpectedMask = topology.ResolveMask(CorePreset.Custom, firstCustomMask);
            secondPreset = CorePreset.Custom;
            secondCustomMask = 1UL << 1;
            secondExpectedMask = topology.ResolveMask(CorePreset.Custom, secondCustomMask);
            Assert.NotEqual(firstExpectedMask, secondExpectedMask);
        }
        else
        {
            firstPreset = CorePreset.AllCores;
            firstExpectedMask = allMask;
            secondPreset = CorePreset.AllCores;
            secondExpectedMask = allMask;
        }

        // findstr.exe waiting on redirected stdin blocks with 0% CPU and needs no network.
        using var child = Process.Start(new ProcessStartInfo
        {
            FileName = "findstr.exe",
            Arguments = "^$",
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        });

        Assert.NotNull(child);

        await using var engine = new RuleEngine(topology, 500);

        try
        {
            await Task.Delay(150);
            Assert.False(child!.HasExited);

            var firstRule = new ProcessRule
            {
                ExecutableName = "findstr.exe",
                DisplayName = "findstr",
                Preset = firstPreset,
                CustomMask = firstCustomMask,
                EnforcementMode = EnforcementMode.HardAffinity,
                IsEnabled = true
            };

            engine.ReplaceRules(new[] { firstRule });
            RuleRuntimeStatus firstStatus = engine.ApplyRuleNow(firstRule);

            Assert.True(firstStatus.AppliedCount >= 1);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualFirst, out ulong sysMask));
            Assert.Equal(firstExpectedMask & sysMask, actualFirst);

            var secondRule = new ProcessRule
            {
                ExecutableName = "findstr.exe",
                DisplayName = "findstr",
                Preset = secondPreset,
                CustomMask = secondCustomMask,
                EnforcementMode = EnforcementMode.HardAffinity,
                IsEnabled = true
            };

            engine.ReplaceRules(new[] { secondRule });
            RuleRuntimeStatus secondStatus = engine.ApplyRuleNow(secondRule);

            Assert.True(secondStatus.AppliedCount >= 1);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualSecond, out _));
            Assert.Equal(secondExpectedMask & sysMask, actualSecond);

            engine.RestoreProcessDefaults("findstr.exe", resetEcoQoS: false, resetPriority: false);
            Assert.True(Win32ProcessApi.TryGetProcessAffinityMask(child.Id, out ulong actualRestored, out _));
            Assert.Equal(allMask & sysMask, actualRestored);
        }
        finally
        {
            try
            {
                if (!child!.HasExited)
                {
                    child.Kill(entireProcessTree: true);
                    child.WaitForExit(3000);
                }
            }
            catch
            {
                // Ignore cleanup error if process already exited
            }
        }
    }
}
